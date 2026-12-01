// Unpacks a tevy.dev GLB (meshopt geometry, KTX2 textures) into a plain GLB Blender can read.
// Only colour textures are kept (turned into PNG); the game sets its own car materials from the
// material names and colours, so ambient-occlusion, roughness and normal maps are dropped.
import { NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS } from '@gltf-transform/extensions';
import { dequantize } from '@gltf-transform/functions';
import { MeshoptDecoder } from 'meshoptimizer';
import { execFileSync } from 'child_process';
import fs from 'fs';
await MeshoptDecoder.ready;
const KTX = process.env.KTX || 'ktx';
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ 'meshopt.decoder': MeshoptDecoder });
const doc = await io.read(process.argv[2]);
const root = doc.getRoot();
const keep = new Set();
for (const m of root.listMaterials()) {
  if (m.getBaseColorTexture()) keep.add(m.getBaseColorTexture());
  m.setOcclusionTexture(null); m.setNormalTexture(null); m.setMetallicRoughnessTexture(null); m.setEmissiveTexture(null);
}
let i = 0;
for (const t of root.listTextures()) {
  if (!keep.has(t)) { t.dispose(); continue; }
  if (t.getMimeType() === 'image/ktx2') {
    const src = `/tmp/tex_${process.pid}_${i}.ktx2`, dst = `/tmp/tex_${process.pid}_${i++}.png`;
    fs.writeFileSync(src, t.getImage());
    execFileSync(KTX, ['extract', '--transcode', 'rgba8', src, dst]);
    t.setImage(fs.readFileSync(dst)).setMimeType('image/png').setURI((t.getName() || 'tex' + i) + '.png');
  }
}
for (const e of root.listExtensionsUsed())
  if (['EXT_meshopt_compression', 'KHR_texture_basisu', 'KHR_mesh_quantization'].includes(e.extensionName)) e.dispose();
await doc.transform(dequantize());
await io.write(process.argv[3], doc);
