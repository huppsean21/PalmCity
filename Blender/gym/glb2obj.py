import json,struct,sys,os,numpy as np
CT={5120:np.int8,5121:np.uint8,5122:np.int16,5123:np.uint16,5125:np.uint32,5126:np.float32}
NC={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def load(p):
    b=open(p,'rb').read(); l=struct.unpack('<I',b[12:16])[0]; j=json.loads(b[20:20+l])
    o=20+l; bl=struct.unpack('<I',b[o:o+4])[0]; bin_=b[o+8:o+8+bl]; return j,bin_
def acc(j,bin_,i):
    a=j['accessors'][i]; bv=j['bufferViews'][a['bufferView']]; dt=np.dtype(CT[a['componentType']]); n=NC[a['type']]
    off=bv.get('byteOffset',0)+a.get('byteOffset',0); stride=bv.get('byteStride',dt.itemsize*n)
    raw=np.frombuffer(bin_,dtype=np.uint8,count=stride*(a['count']-1)+dt.itemsize*n,offset=off)
    arr=np.lib.stride_tricks.as_strided(raw[:0].view(dt) if False else np.frombuffer(bin_,dtype=dt,offset=off,count=(stride*(a['count']-1))//dt.itemsize+n),shape=(a['count'],n),strides=(stride,dt.itemsize)).astype(np.float64)
    if a.get('normalized'):
        m={np.int8:127.,np.uint8:255.,np.int16:32767.,np.uint16:65535.}[CT[a['componentType']]]; arr=np.maximum(arr/m,-1)
    return arr
def mat(n):
    M=np.eye(4)
    if 'matrix' in n: return np.array(n['matrix']).reshape(4,4).T
    t=n.get('translation',[0,0,0]); r=n.get('rotation',[0,0,0,1]); s=n.get('scale',[1,1,1])
    x,y,z,w=r; R=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    M[:3,:3]=R*np.array(s); M[:3,3]=t; return M
def convert(src,dst,name):
    j,bin_=load(src); mats=j.get('materials',[])
    def mname(mi):
        m=mats[mi] if mi<len(mats) else {}; p=m.get('pbrMetallicRoughness',{})
        c=p.get('baseColorFactor',[.8,.8,.8,1])
        return 'm%d_%s_r%02d_k%02d_c%02x%02x%02x'%(mi,''.join(ch for ch in m.get('name','x') if ch.isalnum())[:12],int(round(p.get('roughnessFactor',1)*99)),int(round(p.get('metallicFactor',1)*99)),*[int(round(min(1,x)**(1/2.2)*255)) for x in c[:3]])
    out=[]; vo=1; no=1; used=set()
    def walk(i,P):
        nonlocal vo,no
        n=j['nodes'][i]; W=P@mat(n)
        if 'mesh' in n:
            for pr in j['meshes'][n['mesh']]['primitives']:
                v=acc(j,bin_,pr['attributes']['POSITION'])[:,:3]; nr=acc(j,bin_,pr['attributes']['NORMAL'])[:,:3] if 'NORMAL' in pr['attributes'] else None
                idx=acc(j,bin_,pr['indices'])[:,0].astype(int) if 'indices' in pr else np.arange(len(v))
                vw=(W[:3,:3]@v.T).T+W[:3,3]
                mi=pr.get('material',0); used.add(mi)
                out.append('g %s_%d\nusemtl %s\n'%(n.get('name','n').replace('/','_').replace(' ','_'),len(out),mname(mi)))
                out.append(''.join('v %.5f %.5f %.5f\n'%tuple(p) for p in vw))
                if nr is not None:
                    Ni=np.linalg.inv(W[:3,:3]).T; nw=(Ni@nr.T).T; nw/=np.linalg.norm(nw,axis=1,keepdims=True)+1e-9
                    out.append(''.join('vn %.4f %.4f %.4f\n'%tuple(p) for p in nw))
                    # box-projected UVs in metres (no UVs in the source): lets a tiled wear texture sit on every part
                    ax=np.abs(nw).argmax(1); uv=np.where(ax[:,None]==0,vw[:,[2,1]],np.where(ax[:,None]==1,vw[:,[0,2]],vw[:,[0,1]]))
                    out.append(''.join('vt %.4f %.4f\n'%tuple(p) for p in uv))
                    out.append(''.join('f %d/%d/%d %d/%d/%d %d/%d/%d\n'%(a+vo,a+no,a+no,b+vo,b+no,b+no,c+vo,c+no,c+no) for a,b,c in idx.reshape(-1,3)))
                    no+=len(nr)
                else:
                    out.append(''.join('f %d %d %d\n'%(a+vo,b+vo,c+vo) for a,b,c in idx.reshape(-1,3)))
                vo+=len(v)
        for c in n.get('children',[]): walk(c,W)
    for r in j['scenes'][j.get('scene',0)]['nodes']: walk(r,np.eye(4))
    with open(dst+'.obj','w') as f: f.write('mtllib %s.mtl\n'%name); f.write(''.join(out))
    with open(dst+'.mtl','w') as f:
        for mi in sorted(used):
            m=mats[mi] if mi<len(mats) else {}; p=m.get('pbrMetallicRoughness',{}); c=p.get('baseColorFactor',[.8,.8,.8,1])
            rough=p.get('roughnessFactor',1.0); met=p.get('metallicFactor',1.0 if 'metallicFactor' not in p else p['metallicFactor'])
            f.write('newmtl '+mname(mi)+'\n# %s metal=%.2f rough=%.2f\nKd %.4f %.4f %.4f\nKs %.3f %.3f %.3f\nNs %.1f\nd %.3f\n\n'%(m.get('name',''),met,rough,c[0],c[1],c[2],met,met,met,(1-rough)*200,c[3]))
    return j
if __name__=='__main__':
    for n in sys.argv[2:]:
        convert('glb/%s.glb'%n, os.path.join(sys.argv[1],'Gym_'+n.replace('-','_')), 'Gym_'+n.replace('-','_'))
        print('ok',n)
