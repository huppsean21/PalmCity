// Development bridge: lets the project be compiled, refreshed and play-tested without
// clicking in the editor. It watches the DevLog folder next to Assets for request files
// and writes results back there. Editor only; not part of the game.
//
//   DevLog/refresh.request  -> reimport changed files (triggers a compile)
//   DevLog/play.request     -> enter play mode; file content = seconds to run (default 15)
//   DevLog/stop.request     -> leave play mode
//   DevLog/quit.request     -> save and close Unity
// Results:
//   DevLog/status.txt   heartbeat: editor state
//   DevLog/compile.txt  last compile: errors and warnings
//   DevLog/play.txt     log output of the last play session
//   DevLog/shot.png     screenshot taken near the end of the play session
//   DevLog/play.done    written when the play session has ended

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PalmCity.DevTools
{
    [InitializeOnLoad]
    public static class DevBridge
    {
        static readonly string Dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "DevLog"));
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string KeyPlayStart = "PalmCity.DevBridge.playStart";
        const string KeyPlayDuration = "PalmCity.DevBridge.playDuration";
        const string KeyShotTaken = "PalmCity.DevBridge.shotTaken";

        static double s_nextPoll;
        // Unity's own start-up jobs (the search indexer among them) run as delayed calls and refuse to
        // set up while play mode is starting. If play mode began before they ran, the indexer threw
        // ArgumentOutOfRangeException on every headless run. A call queued from inside a delayed call
        // runs only after the whole first batch, so play requests wait for that.
        static bool s_startupSettled;
        static readonly List<string> s_compileMessages = new List<string>();
        static int s_errors, s_warnings;
        static readonly object s_logLock = new object();

        static DevBridge()
        {
            Directory.CreateDirectory(Dir);

            EditorApplication.update += Update;
            CompilationPipeline.compilationStarted += _ => { s_compileMessages.Clear(); s_errors = 0; s_warnings = 0; };
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;
            CompilationPipeline.compilationFinished += _ => WriteCompileResult();
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            Application.logMessageReceivedThreaded += OnLog;

            EditorApplication.delayCall += EnsureScene;
            EditorApplication.delayCall += WriteShaderReport;
            EditorApplication.delayCall += () => EditorApplication.delayCall += () => s_startupSettled = true;
        }

        static string P(string name) => Path.Combine(Dir, name);

        static void Write(string name, string text)
        {
            try { File.WriteAllText(P(name), text); } catch (Exception) { }
        }

        // ---------- compile ----------

        static void OnAssemblyCompiled(string assembly, CompilerMessage[] messages)
        {
            foreach (var m in messages)
            {
                if (m.type == CompilerMessageType.Error) s_errors++;
                else if (m.type == CompilerMessageType.Warning) s_warnings++;
                else continue;
                s_compileMessages.Add($"{m.type}: {m.file}({m.line},{m.column}): {m.message}");
            }
        }

        static void WriteCompileResult()
        {
            var sb = new StringBuilder();
            sb.AppendLine("RESULT: " + (s_errors == 0 ? "OK" : "FAILED"));
            sb.AppendLine($"errors={s_errors} warnings={s_warnings}");
            sb.AppendLine("time=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            foreach (string m in s_compileMessages) sb.AppendLine(m);
            Write("compile.txt", sb.ToString());
        }

        // ---------- shaders ----------

        static void WriteShaderReport()
        {
            try
            {
                var sb = new StringBuilder();
                int errors = 0;
                foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                    if (shader == null)
                        continue;

                    bool bad = ShaderUtil.ShaderHasError(shader);
                    if (bad) errors++;
                    sb.AppendLine($"{(bad ? "ERROR" : "ok")}: {path}");
                    foreach (var msg in ShaderUtil.GetShaderMessages(shader))
                        sb.AppendLine($"  {msg.severity} line {msg.line}: {msg.message}");
                }
                Write("shaders.txt", $"RESULT: {(errors == 0 ? "OK" : "FAILED")}\ntime={DateTime.Now:yyyy-MM-dd HH:mm:ss}\n" + sb);
            }
            catch (Exception e)
            {
                Write("shaders.txt", "RESULT: UNKNOWN\n" + e);
            }
        }

        // ---------- models ----------

        /// <summary>Describes every imported model under Resources/Vehicles: parts, sizes, materials.</summary>
        static void WriteModelReport()
        {
            var sb = new StringBuilder();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Resources/Vehicles" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (go == null)
                        continue;

                    sb.AppendLine("MODEL " + Path.GetFileNameWithoutExtension(path) + " rootScale=" + go.transform.localScale + " rootRot=" + go.transform.localEulerAngles);
                    foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                    {
                        if (t == go.transform)
                            continue;
                        var mf = t.GetComponent<MeshFilter>();
                        var mr = t.GetComponent<MeshRenderer>();
                        string mesh = "";
                        if (mf != null && mf.sharedMesh != null)
                        {
                            Bounds b = mf.sharedMesh.bounds;
                            mesh = $" size={b.size.x:F2},{b.size.y:F2},{b.size.z:F2} centre={b.center.x:F2},{b.center.y:F2},{b.center.z:F2} verts={mf.sharedMesh.vertexCount}";
                        }
                        string mats = "";
                        if (mr != null)
                            foreach (Material m in mr.sharedMaterials)
                                mats += (m != null ? m.name : "null") + "|";
                        sb.AppendLine($"  {t.name} parent={t.parent.name} pos={t.localPosition.x:F2},{t.localPosition.y:F2},{t.localPosition.z:F2} rot={t.localEulerAngles.x:F0},{t.localEulerAngles.y:F0},{t.localEulerAngles.z:F0} scale={t.localScale.x:F2},{t.localScale.y:F2},{t.localScale.z:F2}{mesh} mats={mats}");
                    }
                }
            }
            catch (Exception e)
            {
                sb.AppendLine("ERROR " + e);
            }
            Write("models.txt", sb.ToString());
        }

        // ---------- scene ----------

        static void EnsureScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                return;

            try
            {
                if (!File.Exists(ScenePath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                    AssetDatabase.Refresh();
                }

                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

                if (EditorSceneManager.GetActiveScene().path != ScenePath)
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                PlayerSettings.runInBackground = true;

                // linear colour is needed for believable lighting
                if (PlayerSettings.colorSpace != ColorSpace.Linear)
                    PlayerSettings.colorSpace = ColorSpace.Linear;
            }
            catch (Exception e)
            {
                Write("bridge_error.txt", e.ToString());
            }
        }

        // ---------- play mode ----------

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                Write("play.txt", "");
                try { File.Delete(P("play.done")); } catch (Exception) { }
            }
            else if (change == PlayModeStateChange.EnteredPlayMode)
            {
                SessionState.SetFloat(KeyPlayStart, (float)EditorApplication.timeSinceStartup);
                SessionState.SetBool(KeyShotTaken, false);
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                Write("play.done", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            }
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            lock (s_logLock)
            {
                try
                {
                    string line = $"[{type}] {condition}\n";
                    if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                        line += stackTrace + "\n";
                    File.AppendAllText(P("play.txt"), line);
                }
                catch (Exception) { }
            }
        }

        // ---------- polling ----------

        static bool Take(string name, out string content)
        {
            content = null;
            string path = P(name);
            if (!File.Exists(path))
                return false;
            try { content = File.ReadAllText(path); } catch (Exception) { content = ""; }
            try { File.Delete(path); } catch (Exception) { return false; }
            return true;
        }

        static void Update()
        {
            double now = EditorApplication.timeSinceStartup;

            if (EditorApplication.isPlaying)
            {
                float start = SessionState.GetFloat(KeyPlayStart, (float)now);
                float duration = SessionState.GetFloat(KeyPlayDuration, 0f);
                if (duration > 0f)
                {
                    if (!SessionState.GetBool(KeyShotTaken, false) && now - start > Mathf.Max(1f, duration - 2f))
                    {
                        SessionState.SetBool(KeyShotTaken, true);
                        try { ScreenCapture.CaptureScreenshot(P("shot.png")); } catch (Exception) { }
                    }
                    if (now - start > duration)
                    {
                        SessionState.SetFloat(KeyPlayDuration, 0f);
                        EditorApplication.isPlaying = false;
                    }
                }
            }

            if (now < s_nextPoll)
                return;
            s_nextPoll = now + 1.0;

            Write("status.txt",
                $"time={DateTime.Now:yyyy-MM-dd HH:mm:ss}\nunity={Application.unityVersion}\n" +
                $"compiling={EditorApplication.isCompiling}\nplaying={EditorApplication.isPlaying}\n" +
                $"scene={EditorSceneManager.GetActiveScene().path}\n");

            // close Unity without anyone touching the screen (not while playing)
            if (!EditorApplication.isPlaying && Take("quit.request", out _))
            {
                AssetDatabase.SaveAssets();
                File.WriteAllText(P("quit.done"), System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                EditorApplication.Exit(0);
                return;
            }

            if (Take("refresh.request", out _))
            {
                AssetDatabase.Refresh();
                EditorApplication.delayCall += WriteShaderReport;
            }

            // the first attempt can land while the editor is still compiling, so keep trying
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling
                && EditorSceneManager.GetActiveScene().path != ScenePath)
                EnsureScene();

            if (Take("models.request", out _))
                WriteModelReport();

            if (Take("stop.request", out _) && EditorApplication.isPlaying)
                EditorApplication.isPlaying = false;

            if (s_startupSettled && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling
                && Take("play.request", out string content))
            {
                if (!float.TryParse((content ?? "").Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float seconds) || seconds <= 0f)
                    seconds = 15f;

                EnsureScene();
                SessionState.SetFloat(KeyPlayDuration, seconds);
                EditorApplication.isPlaying = true;
            }
        }
    }
}
