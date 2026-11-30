import bpy, addon_utils
print("version", bpy.app.version_string)
print("export_scene ops", [o for o in dir(bpy.ops.export_scene)])
print("wm exports", [o for o in dir(bpy.ops.wm) if "export" in o])
print("fbx addon", [m.__name__ for m in addon_utils.modules() if "fbx" in m.__name__.lower() or "gltf" in m.__name__.lower()])
print("objects", [o.name for o in bpy.data.objects])
