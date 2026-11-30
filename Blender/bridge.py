# Palm City <-> Blender bridge.
# Run once inside Blender. It then checks this folder every second for run.request,
# a text file naming a script in this folder. It runs that script and writes log.txt.
# status.txt is a heartbeat showing the bridge is alive.
import bpy, os, time, traceback, io, contextlib

ROOT = r"C:\PalmCity\Blender"
OUT = r"C:\PalmCity\Assets\Resources\Models"

def _palm_city_tick():
    try:
        req = os.path.join(ROOT, "run.request")
        if os.path.exists(req):
            with open(req) as f:
                name = f.read().strip()
            os.remove(req)
            log = os.path.join(ROOT, "log.txt")
            buf = io.StringIO()
            try:
                with open(os.path.join(ROOT, name)) as f:
                    src = f.read()
                scope = {"__name__": "__main__", "ROOT": ROOT, "OUT": OUT}
                with contextlib.redirect_stdout(buf):
                    exec(compile(src, name, "exec"), scope)
                with open(log, "w") as f:
                    f.write("OK " + name + "\n" + buf.getvalue())
            except Exception:
                with open(log, "w") as f:
                    f.write("ERROR " + name + "\n" + buf.getvalue() + "\n" + traceback.format_exc())
        with open(os.path.join(ROOT, "status.txt"), "w") as f:
            f.write(time.strftime("%Y-%m-%d %H:%M:%S") + " blender " + bpy.app.version_string)
    except Exception:
        pass
    return 1.0

if not bpy.app.timers.is_registered(_palm_city_tick):
    bpy.app.timers.register(_palm_city_tick, persistent=True)
print("Palm City bridge running")
