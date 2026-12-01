using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PalmCity.DevTools
{
    /// <summary>
    /// Command line check of the character models without playing the game: stands the player, an
    /// officer and some of the crowd in a row, poses them in a few animator states and saves pictures
    /// to DevLog/shots/probe_*.png. Run with -executeMethod PalmCity.DevTools.CharacterProbe.Run
    /// </summary>
    public static class CharacterProbe
    {
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharacterImport.ControllerPath);
            string[] paths =
            {
                "Assets/Resources/Characters/Player/Player.fbx", "Assets/Resources/Characters/Police/Officer.fbx",
                "Assets/Resources/Characters/Crowd/Man_Suit.fbx", "Assets/Resources/Characters/Crowd/Woman_Casual.fbx",
                "Assets/Resources/Characters/Crowd/Man_Worker.fbx", "Assets/Resources/Characters/Crowd/Woman_Punk.fbx",
            };
            var anims = new Animator[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                GameObject go = Object.Instantiate(prefab);
                go.transform.position = new Vector3((i - (paths.Length - 1) * 0.5f) * 0.9f, 0f, 0f);
                Animator a = go.GetComponent<Animator>();
                a.runtimeAnimatorController = controller;
                a.applyRootMotion = false;
                a.Rebind();
                anims[i] = a;
            }
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(3f, 1f, 3f);
            Camera cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 1.3f, 4.6f), Quaternion.LookRotation(new Vector3(0f, -0.08f, -1f)));
            cam.backgroundColor = new Color(0.6f, 0.7f, 0.8f);
            cam.clearFlags = CameraClearFlags.SolidColor;

            foreach (string state in new[] { "Idle", "Walk", "Sprint", "Driving", "Punch", "Death", "Aim" })
            {
                foreach (Animator a in anims)
                {
                    if (state == "Aim") { a.Play("Idle", 0, 0.3f); a.SetLayerWeight(1, 1f); a.Play("Aim", 1, 0.5f); }
                    else { a.SetLayerWeight(1, 0f); a.Play(state, 0, state == "Death" ? 0.99f : 0.3f); }
                    a.Update(0f);
                    a.Update(0.02f);
                }
                Animator p = anims[0];
                Transform hips = p.GetBoneTransform(HumanBodyBones.Hips), head = p.GetBoneTransform(HumanBodyBones.Head);
                Transform hips1 = anims[2].GetBoneTransform(HumanBodyBones.Hips), head1 = anims[2].GetBoneTransform(HumanBodyBones.Head);
                Debug.Log($"PROBE {state}: player hips={hips.position} head={head.position} lean={(head.position - hips.position).normalized}  crowd hips={hips1.position} head={head1.position} lean={(head1.position - hips1.position).normalized}");
                if (state == "Sprint")
                    Debug.Log("PROBE sprinting leans " + ((head.position - hips.position).z > 0f ? "forward (+Z): bodies face the right way" : "backward: bodies face -Z, check the clip import"));
                Save(cam, "probe_" + state);
            }
            cam.transform.SetPositionAndRotation(new Vector3(3.6f, 1.3f, 0.6f), Quaternion.LookRotation(new Vector3(-1f, -0.08f, -0.1f)));
            Save(cam, "probe_side_aim");
            EditorApplication.Exit(0);
        }

        /// <summary>
        /// Command line: how fast each locomotion clip really travels. Samples the clip on the player and
        /// reports how far the hips drift forward (root motion left in the pose) and how fast the planted foot
        /// moves back. Run with -executeMethod PalmCity.DevTools.CharacterProbe.Gait
        /// </summary>
        public static void Gait()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/Player/Player.fbx"));
            Animator a = go.GetComponent<Animator>();
            a.applyRootMotion = false;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/Characters/Animations/HumanAnims.fbx"))
            {
                if (!(o is AnimationClip c) || c.name.StartsWith("__preview__")) continue;
                if (c.name != "Walk" && c.name != "Run" && c.name != "Sprint" && c.name != "WalkFormal") continue;
                const int N = 120;
                var L = new Vector3[N + 1]; var R = new Vector3[N + 1];
                for (int i = 0; i <= N; i++)
                {
                    c.SampleAnimation(go, c.length * i / N);
                    L[i] = a.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                    R[i] = a.GetBoneTransform(HumanBodyBones.RightFoot).position;
                }
                float minL = float.MaxValue, minR = float.MaxValue;
                for (int i = 0; i <= N; i++) { minL = Mathf.Min(minL, L[i].y); minR = Mathf.Min(minR, R[i].y); }
                Vector3 vec = Vector3.zero; float time = 0f, dt = c.length / N;
                for (int i = 1; i <= N; i++)
                {
                    // a foot is planted while it is within 4 cm of its lowest point
                    if (L[i].y < minL + 0.04f && L[i - 1].y < minL + 0.04f) { vec += L[i] - L[i - 1]; time += dt; }
                    if (R[i].y < minR + 0.04f && R[i - 1].y < minR + 0.04f) { vec += R[i] - R[i - 1]; time += dt; }
                }
                vec.y = 0f;
                Debug.Log($"GAIT {c.name}: length={c.length:F2}s planted {time / c.length * 100f:F0}% of the cycle, planted foot velocity={(vec / Mathf.Max(time, 1e-4f)).ToString("F2")} => native speed {(vec.magnitude / Mathf.Max(time, 1e-4f)):F2} m/s");
            }
            EditorApplication.Exit(0);
        }

        static void Save(Camera cam, string name)
        {
            var rt = new RenderTexture(960, 540, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            tex.Apply();
            string dir = Path.Combine(Application.dataPath, "..", "DevLog", "shots");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
        }
    }
}
