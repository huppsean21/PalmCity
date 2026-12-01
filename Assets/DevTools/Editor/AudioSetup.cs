// Builds the game's AudioMixer (Assets/Resources/Audio/PalmCityMixer.mixer) when it is missing, and sets
// import options for the sound files under Assets/Resources/Audio. Unity has no public API for making a
// mixer from code, so this drives the editor's own mixer classes by reflection, the same calls the
// Create > Audio Mixer menu and the "+" group button make.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace PalmCity.DevTools
{
    [InitializeOnLoad]
    public static class AudioSetup
    {
        public const string MixerPath = "Assets/Resources/Audio/PalmCityMixer.mixer";
        /// <summary>The mixer's groups under Master; each exposes its volume as "&lt;name&gt;Vol" for ducking.</summary>
        public static readonly string[] Groups = { "SFX", "Ambience", "Vehicles", "Voice", "Music" };

        static AudioSetup()
        {
            EditorApplication.delayCall += EnsureMixer;
        }

        [MenuItem("PalmCity/Rebuild Audio Mixer")]
        static void Rebuild()
        {
            AssetDatabase.DeleteAsset(MixerPath);
            EnsureMixer();
        }

        public static void EnsureMixer()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (existing != null && existing.FindMatchingGroups("Master/Music").Length == 1)
                return;
            if (existing != null)
            {
                // an incomplete mixer (from a failed earlier build) is replaced
                Debug.LogWarning("AudioSetup: rebuilding incomplete " + MixerPath);
                AssetDatabase.DeleteAsset(MixerPath);
            }
            try
            {
                Build();
                Debug.Log("AudioSetup: built " + MixerPath);
            }
            catch (Exception e)
            {
                Debug.LogError("AudioSetup: could not build the mixer: " + e);
            }
        }

        static void Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MixerPath));
            Assembly editor = typeof(Editor).Assembly;
            Type controllerType = editor.GetType("UnityEditor.Audio.AudioMixerController", true);
            Type groupType = editor.GetType("UnityEditor.Audio.AudioMixerGroupController", true);
            Type pathType = editor.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);
            Type exposedType = editor.GetType("UnityEditor.Audio.ExposedAudioParameter", false)
                ?? typeof(AudioMixer).Assembly.GetType("UnityEditor.Audio.ExposedAudioParameter", false);
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

            object controller = controllerType.GetMethod("CreateMixerControllerAtPath", all).Invoke(null, new object[] { MixerPath });
            object master = controllerType.GetProperty("masterGroup", all).GetValue(controller);
            MethodInfo createGroup = controllerType.GetMethod("CreateNewGroup", all);
            MethodInfo addChild = controllerType.GetMethod("AddChildToParent", all);
            MethodInfo addToView = controllerType.GetMethod("AddGroupToCurrentView", all);
            MethodInfo addExposed = controllerType.GetMethod("AddExposedParameter", all);
            MethodInfo volumeGuid = groupType.GetMethod("GetGUIDForVolume", all);

            var names = new Dictionary<GUID, string>();
            foreach (string name in Groups)
            {
                object group = createGroup.Invoke(controller, new object[] { name, false });
                addChild.Invoke(controller, new[] { group, master });
                // (only for the mixer window's layout; a fresh controller may have no view yet)
                try { addToView?.Invoke(controller, new[] { group }); } catch (TargetInvocationException) { }
                GUID guid = (GUID)volumeGuid.Invoke(group, null);
                object path = Activator.CreateInstance(pathType, all, null, new[] { group, (object)guid }, null);
                addExposed.Invoke(controller, new[] { path });
                names[guid] = name + "Vol";
            }

            // give the exposed volumes their names (they are created as MyExposedParam, MyExposedParam 1, ...)
            PropertyInfo exposedProp = controllerType.GetProperty("exposedParameters", all);
            Array exposed = (Array)exposedProp.GetValue(controller);
            Type elem = exposed.GetType().GetElementType();
            FieldInfo nameField = elem.GetField("name", all), guidField = elem.GetField("guid", all);
            for (int i = 0; i < exposed.Length; i++)
            {
                object p = exposed.GetValue(i);
                if (names.TryGetValue((GUID)guidField.GetValue(p), out string n))
                {
                    nameField.SetValue(p, n);
                    exposed.SetValue(p, i);
                }
            }
            exposedProp.SetValue(controller, exposed);
            controllerType.GetMethod("OnChangedExposedParameter", all)?.Invoke(controller, null);

            EditorUtility.SetDirty((UnityEngine.Object)controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceUpdate);
        }
    }

    /// <summary>Import options for game sounds: short sounds decompress on load, long beds stream; 3D sounds are mono.</summary>
    public class AudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/"))
                return;
            var importer = (AudioImporter)assetImporter;
            string folder = assetPath.Substring("Assets/Resources/Audio/".Length);
            bool stereoBed = folder.StartsWith("Ambience/") || folder.StartsWith("Weather/Rain") || folder.StartsWith("UI/") || folder.StartsWith("Music/");
            importer.forceToMono = !stereoBed;
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            long bytes = new FileInfo(assetPath).Length;
            bool radio = folder.StartsWith("Music/");
            // radio songs are long: stream them so ten stations do not sit in memory at once
            s.loadType = radio ? AudioClipLoadType.Streaming : (bytes > 400_000 ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad);
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = radio ? 0.55f : 0.7f;
            s.preloadAudioData = !radio;
            importer.defaultSampleSettings = s;
            importer.loadInBackground = radio;
        }
    }
}
