using System.Collections.Generic;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// GTA V old-gen style HUD radar: a rectangle in the bottom-left, health and armour
    /// bars under it, a flat top-down view on foot and a tilted 3D view while driving.
    /// Icons, the GPS route and the police search circle are drawn by us (no borrowed art).
    /// </summary>
    public partial class Radar : MonoBehaviour
    {
        public static Radar Instance { get; private set; }

        public const float FootRange = 90f;
        public const float DriveRange = 140f;
        public const float ArrivalDistance = 8f;
        public const float FootPitch = 89.5f;
        public const float DrivePitch = 48f;
        public const int TextureWidth = 384;
        public const int TextureHeight = 256;

        public enum ViewMode { Flat, Tilted }

        public ViewMode Mode { get; private set; } = ViewMode.Flat;
        public Rect ScreenRect { get; private set; }
        public Rect HealthBarRect { get; private set; }
        public Rect ArmourBarRect { get; private set; }
        public float HealthFraction { get; private set; }
        public float ArmourFraction { get; private set; }
        public float VehicleFraction { get; private set; }
        public RenderTexture MapTexture { get; private set; }
        public Camera MapCamera { get; private set; }
        public Vector3? Waypoint { get; private set; }
        public readonly List<Vector3> Route = new List<Vector3>();
        public int RoutePoints => Route.Count;
        public int ArrivalClears { get; private set; }
        public int IconCount { get; private set; }
        public bool SearchCircleVisible { get; private set; }
        public float SearchRadiusDrawn { get; private set; }
        public float MapYaw { get; private set; }
        public float MapRange { get; private set; }

        Texture2D m_white, m_ring, m_mask;
        GUIStyle m_star, m_label;
        readonly List<Vector3> m_scratch = new List<Vector3>();

        public static Radar Create(Transform parent)
        {
            var go = new GameObject("Radar");
            go.transform.SetParent(parent, false);
            return go.AddComponent<Radar>();
        }

        void Awake()
        {
            Instance = this;
            MapTexture = new RenderTexture(TextureWidth, TextureHeight, 16, RenderTextureFormat.ARGB32)
            {
                name = "PalmCityRadar",
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var camGo = new GameObject("RadarCamera");
            camGo.transform.SetParent(transform, false);
            MapCamera = camGo.AddComponent<Camera>();
            MapCamera.enabled = false;
            MapCamera.orthographic = true;
            MapCamera.nearClipPlane = 1f;
            MapCamera.farClipPlane = 400f;
            MapCamera.clearFlags = CameraClearFlags.SolidColor;
            MapCamera.backgroundColor = new Color(0.08f, 0.12f, 0.14f, 1f);
            MapCamera.targetTexture = MapTexture;
            MapCamera.depth = -20;
            MapCamera.allowMSAA = false;
            MapCamera.allowHDR = false;
            // leave the main camera as the one tagged MainCamera
            camGo.tag = "Untagged";
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (MapCamera != null) MapCamera.targetTexture = null;
            if (MapTexture != null) MapTexture.Release();
        }

        void Update()
        {
            Game game = Game.Instance;
            if (game == null || game.Player == null || game.Paused) return;
            if (GameInput.WaypointDown) PinFromView();
        }

        void LateUpdate()
        {
            Game game = Game.Instance;
            if (game == null || game.Player == null || game.Paused)
                return;

            PlayerController player = game.Player;
            bool driving = player.CurrentCar != null;
            Mode = driving ? ViewMode.Tilted : ViewMode.Flat;
            MapRange = driving ? DriveRange : FootRange;
            MapYaw = driving && player.CurrentCar != null
                ? player.CurrentCar.transform.eulerAngles.y
                : player.lookYaw;

            Vector3 centre = player.CurrentCar != null
                ? player.CurrentCar.transform.position
                : player.transform.position;

            HealthFraction = player.maxHealth > 0.01f ? Mathf.Clamp01(player.health / player.maxHealth) : 0f;
            ArmourFraction = player.maxArmour > 0.01f ? Mathf.Clamp01(player.armour / player.maxArmour) : 0f;
            VehicleFraction = (driving && player.CurrentCar.maxHealth > 0.01f)
                ? Mathf.Clamp01(player.CurrentCar.health / player.CurrentCar.maxHealth) : 0f;

            TickWaypoint(centre);
            UpdateCamera(centre, driving);
            CountIcons(game, centre);

            PlayerState me = game.Me;
            SearchCircleVisible = me != null && me.Stars > 0 && me.HasSearch;
            SearchRadiusDrawn = SearchCircleVisible ? Wanted.SearchRadiusFor(me.Stars) : 0f;

            LayoutBars();
        }

        void LayoutBars()
        {
            float w = Screen.width, h = Screen.height;
            if (w < 2f) { w = 1280f; h = 720f; }
            float rw = Mathf.Clamp(h * 0.28f * TextureWidth / TextureHeight, 180f, 420f);
            float rh = rw * TextureHeight / TextureWidth;
            float x = 22f, y = h - rh - 78f;
            ScreenRect = new Rect(x, y, rw, rh);
            HealthBarRect = new Rect(x, y + rh + 6f, rw, 10f);
            ArmourBarRect = new Rect(x, y + rh + 20f, rw, 10f);
        }

        void UpdateCamera(Vector3 centre, bool driving)
        {
            if (MapCamera == null) return;

            float pitch = driving ? DrivePitch : FootPitch;
            MapCamera.orthographic = !driving;
            if (driving)
            {
                MapCamera.fieldOfView = 50f;
                float back = MapRange * 0.55f;
                float up = MapRange * 0.85f;
                Quaternion rot = Quaternion.Euler(pitch, MapYaw, 0f);
                MapCamera.transform.SetPositionAndRotation(centre + rot * new Vector3(0f, 0f, -back) + Vector3.up * up, rot);
            }
            else
            {
                MapCamera.orthographicSize = MapRange * 0.55f;
                MapCamera.aspect = (float)TextureWidth / TextureHeight;
                MapCamera.transform.SetPositionAndRotation(
                    centre + Vector3.up * 180f,
                    Quaternion.Euler(90f, MapYaw, 0f));
            }

            RenderMap();
        }

        /// <summary>Test only: how the map camera is drawn. Cheap (the default), Legacy (every light and shadow, as before) or Off.</summary>
        public enum MapCost { Cheap, Legacy, Off }
        public static MapCost CostForTest = MapCost.Cheap;
        /// <summary>Main-thread milliseconds the last map render took, and the total over all of them.</summary>
        public static float LastRenderMs { get; private set; }
        public static double TotalRenderMs { get; private set; }
        public static int RenderCount { get; private set; }

        /// <summary>
        /// The map camera is a second full scene render every frame. A 384x256 minimap does not need the sun's shadow
        /// cascades or a pile of pixel lights, which in a dense district nearly doubled the cost of every driving frame.
        /// </summary>
        void RenderMap()
        {
            if (CostForTest == MapCost.Off) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (CostForTest == MapCost.Legacy)
                MapCamera.Render();
            else
            {
                float shadowDistance = QualitySettings.shadowDistance;
                int pixelLights = QualitySettings.pixelLightCount;
                QualitySettings.shadowDistance = 0f;
                QualitySettings.pixelLightCount = 1;
                try { MapCamera.Render(); }
                finally
                {
                    QualitySettings.shadowDistance = shadowDistance;
                    QualitySettings.pixelLightCount = pixelLights;
                }
            }
            sw.Stop();
            LastRenderMs = (float)sw.Elapsed.TotalMilliseconds;
            TotalRenderMs += LastRenderMs;
            RenderCount++;
        }

        void TickWaypoint(Vector3 centre)
        {
            if (!Waypoint.HasValue) return;
            Vector3 d = Waypoint.Value - centre;
            d.y = 0f;
            if (d.magnitude <= ArrivalDistance)
            {
                ClearWaypoint();
                ArrivalClears++;
                if (Game.Instance != null && Game.Instance.Hud != null)
                    Game.Instance.Hud.Toast("You have arrived");
            }
        }

        void CountIcons(Game game, Vector3 centre)
        {
            int n = 1; // player
            foreach (Car car in Car.All)
            {
                if (car == null || car == game.Player.CurrentCar) continue;
                if (Horizontal(car.transform.position, centre) < MapRange * 1.2f) n++;
            }
            if (game.Roads != null)
            {
                foreach (TrafficCar tc in game.Roads.Cars)
                {
                    if (tc == null) continue;
                    if (Horizontal(tc.transform.position, centre) < MapRange * 1.2f) n++;
                }
            }
            if (game.Heat != null)
            {
                foreach (PoliceCar cop in game.Heat.Cops)
                {
                    if (cop == null) continue;
                    if (Horizontal(cop.transform.position, centre) < MapRange * 1.4f) n++;
                }
            }
            if (Waypoint.HasValue) n++;
            IconCount = n;
        }

        public void SetWaypoint(Vector3 world)
        {
            Waypoint = new Vector3(world.x, 0f, world.z);
            RebuildRoute();
        }

        public void ClearWaypoint()
        {
            Waypoint = null;
            Route.Clear();
        }

        /// <summary>Drops a pin on the ground in the middle of the camera view, or clears one you have reached.</summary>
        public void PinFromView()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            Vector3 hit;
            if (Physics.Raycast(ray, out RaycastHit rh, 400f, ~0, QueryTriggerInteraction.Ignore))
                hit = rh.point;
            else
            {
                // the ground plane
                float t = -ray.origin.y / Mathf.Min(-0.01f, ray.direction.y);
                hit = ray.origin + ray.direction * Mathf.Max(4f, t);
            }
            if (Waypoint.HasValue && Horizontal(Waypoint.Value, hit) < 12f)
                ClearWaypoint();
            else
                SetWaypoint(hit);
        }

        public void RebuildRoute()
        {
            Route.Clear();
            if (!Waypoint.HasValue) return;
            Game game = Game.Instance;
            Vector3 from = game != null && game.Player != null ? (game.Player.CurrentCar != null
                ? game.Player.CurrentCar.transform.position : game.Player.transform.position)
                : Vector3.zero;
            CityPath.Find(from, Waypoint.Value, Route);
        }

        public Vector2 WorldToRadar(Vector3 world)
        {
            if (MapCamera == null) return new Vector2(-1f, -1f);
            Vector3 v = MapCamera.WorldToViewportPoint(world);
            if (v.z < 0f) return new Vector2(-1f, -1f);
            return new Vector2(v.x, v.y);
        }

        public static float Horizontal(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        void OnGUI()
        {
            Game game = Game.Instance;
            if (game == null || game.Player == null) return;
            if (Event.current.type != EventType.Repaint) return;
            EnsureArt();

            LayoutBars();

            // frame and map
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.DrawTexture(new Rect(ScreenRect.x - 4, ScreenRect.y - 4, ScreenRect.width + 8, ScreenRect.height + 8), m_white);
            GUI.color = Color.white;
            if (MapTexture != null)
                GUI.DrawTexture(ScreenRect, MapTexture, ScaleMode.StretchToFill, false);
            GUI.color = new Color(0.75f, 0.8f, 0.7f, 0.35f);
            GUI.DrawTexture(ScreenRect, m_mask);
            GUI.color = new Color(0.15f, 0.18f, 0.16f, 1f);
            DrawBorder(ScreenRect, 2f);

            DrawSearchCircle(game.Me);
            DrawRoute();
            DrawBlips(game);
            DrawBars();
            DrawStars(game.Me);
        }

        void DrawBars()
        {
            DrawBar(HealthBarRect, HealthFraction, new Color(0.18f, 0.72f, 0.28f), new Color(0.05f, 0.12f, 0.06f));
            DrawBar(ArmourBarRect, ArmourFraction, new Color(0.25f, 0.55f, 0.95f), new Color(0.05f, 0.08f, 0.16f));
            if (VehicleFraction > 0f)
            {
                Rect v = new Rect(HealthBarRect.x, HealthBarRect.y - 12f, HealthBarRect.width, 8f);
                DrawBar(v, VehicleFraction, new Color(0.85f, 0.85f, 0.7f), new Color(0.12f, 0.12f, 0.1f));
            }
        }

        void DrawBar(Rect rect, float fraction, Color fill, Color back)
        {
            GUI.color = back;
            GUI.DrawTexture(rect, m_white);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, (rect.width - 2) * Mathf.Clamp01(fraction), rect.height - 2), m_white);
            GUI.color = new Color(0.05f, 0.05f, 0.05f, 0.9f);
            DrawBorder(rect, 1f);
            GUI.color = Color.white;
        }

        void DrawStars(PlayerState me)
        {
            if (me == null || me.Stars <= 0) return;
            bool fading = me.HasSearch && me.OutsideSearch > 1.5f && Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f;
            float x = ScreenRect.x + ScreenRect.width * 0.5f - Wanted.MaxStars * 16f;
            float y = ScreenRect.y - 34f;
            for (int i = 0; i < Wanted.MaxStars; i++)
            {
                Rect r = new Rect(x + i * 32f, y, 30f, 30f);
                m_star.normal.textColor = Color.black;
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), "★", m_star);
                m_star.normal.textColor = i < me.Stars
                    ? (fading ? new Color(1f, 0.95f, 0.7f) : new Color(1f, 0.82f, 0.12f))
                    : new Color(0.25f, 0.25f, 0.25f, 0.7f);
                GUI.Label(r, "★", m_star);
            }
        }

        void DrawSearchCircle(PlayerState me)
        {
            if (me == null || !SearchCircleVisible || MapCamera == null) return;
            float radius = SearchRadiusDrawn;
            m_scratch.Clear();
            int steps = 48;
            for (int i = 0; i <= steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                Vector3 p = me.SearchOrigin + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
                Vector2 uv = WorldToRadar(p);
                if (uv.x < 0f) continue;
                m_scratch.Add(new Vector3(ScreenRect.x + uv.x * ScreenRect.width, ScreenRect.y + (1f - uv.y) * ScreenRect.height, 0f));
            }
            GUI.color = new Color(0.7f, 0.15f, 0.12f, 0.85f);
            for (int i = 1; i < m_scratch.Count; i++)
                DrawSegment(m_scratch[i - 1], m_scratch[i], 3f);
            GUI.color = Color.white;
        }

        void DrawRoute()
        {
            if (Route.Count < 2 || MapCamera == null) return;
            GUI.color = new Color(0.45f, 0.85f, 1f, 0.95f);
            Vector2 prev = Vector2.zero;
            bool has = false;
            for (int i = 0; i < Route.Count; i++)
            {
                Vector2 uv = WorldToRadar(Route[i]);
                if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f)
                {
                    has = false;
                    continue;
                }
                Vector2 pt = new Vector2(ScreenRect.x + uv.x * ScreenRect.width, ScreenRect.y + (1f - uv.y) * ScreenRect.height);
                if (has) DrawSegment(prev, pt, 3f);
                prev = pt;
                has = true;
            }
            GUI.color = Color.white;
        }

        void DrawBlips(Game game)
        {
            Vector3 centre = game.Player.CurrentCar != null
                ? game.Player.CurrentCar.transform.position
                : game.Player.transform.position;

            if (game.Roads != null)
            {
                foreach (TrafficCar tc in game.Roads.Cars)
                {
                    if (tc == null) continue;
                    DrawBlip(tc.transform.position, tc.transform.eulerAngles.y, new Color(0.82f, 0.82f, 0.78f), 5f, false);
                }
            }
            foreach (Car car in Car.All)
            {
                if (car == null || car == game.Player.CurrentCar) continue;
                bool cop = car.Spec != null && car.Spec.cls == VehicleClass.Police;
                DrawBlip(car.transform.position, car.transform.eulerAngles.y,
                    cop ? new Color(0.25f, 0.45f, 1f) : new Color(0.9f, 0.9f, 0.85f), cop ? 7f : 5f, cop);
            }
            if (game.Heat != null)
            {
                foreach (PoliceCar cop in game.Heat.Cops)
                {
                    if (cop == null) continue;
                    DrawBlip(cop.transform.position, cop.transform.eulerAngles.y, new Color(0.2f, 0.4f, 1f), 8f, true);
                }
            }
            if (Waypoint.HasValue)
                DrawBlip(Waypoint.Value, 0f, new Color(0.95f, 0.45f, 0.85f), 9f, false, diamond: true);

            // player last, on top: our own chevron, not a borrowed icon
            float yaw = game.Player.CurrentCar != null
                ? game.Player.CurrentCar.transform.eulerAngles.y
                : game.Player.lookYaw;
            DrawBlip(centre, yaw, new Color(1f, 1f, 1f), 9f, false, chevron: true);
        }

        void DrawBlip(Vector3 world, float yaw, Color color, float size, bool star, bool diamond = false, bool chevron = false)
        {
            Vector2 uv = WorldToRadar(world);
            if (uv.x < 0.02f || uv.x > 0.98f || uv.y < 0.02f || uv.y > 0.98f) return;
            float px = ScreenRect.x + uv.x * ScreenRect.width;
            float py = ScreenRect.y + (1f - uv.y) * ScreenRect.height;
            float a = Mathf.DeltaAngle(MapYaw, yaw);
            GUI.color = color;
            Rect r = new Rect(px - size * 0.5f, py - size * 0.5f, size, size);
            if (chevron)
            {
                // a simple heading triangle from two overlapping rects
                Matrix4x4 old = GUI.matrix;
                GUIUtility.RotateAroundPivot(a, new Vector2(px, py));
                GUI.DrawTexture(new Rect(px - 4, py - 8, 8, 16), m_white);
                GUI.DrawTexture(new Rect(px - 6, py - 2, 12, 6), m_white);
                GUI.matrix = old;
            }
            else if (diamond)
            {
                Matrix4x4 old = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(px, py));
                GUI.DrawTexture(r, m_white);
                GUI.matrix = old;
            }
            else
            {
                GUI.DrawTexture(r, m_white);
                if (star && m_star != null)
                {
                    m_star.normal.textColor = Color.white;
                    GUI.Label(new Rect(px - 7, py - 10, 16, 16), "★", m_star);
                }
            }
            GUI.color = Color.white;
        }

        void DrawSegment(Vector3 a, Vector3 b, float thickness)
        {
            Vector2 d = (Vector2)(b - a);
            float len = d.magnitude;
            if (len < 0.5f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(ang, a);
            GUI.DrawTexture(new Rect(a.x, a.y - thickness * 0.5f, len, thickness), m_white);
            GUI.matrix = old;
        }

        void DrawBorder(Rect r, float t)
        {
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), m_white);
            GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), m_white);
            GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), m_white);
            GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), m_white);
        }

        void EnsureArt()
        {
            if (m_white == null) m_white = Texture2D.whiteTexture;
            if (m_star == null)
                m_star = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            if (m_label == null)
                m_label = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperLeft };
            if (m_mask == null)
            {
                m_mask = new Texture2D(8, 8, TextureFormat.RGBA32, false);
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 8; x++)
                        m_mask.SetPixel(x, y, new Color(1f, 1f, 1f, (x == 0 || y == 0 || x == 7 || y == 7) ? 1f : 0f));
                m_mask.Apply();
            }
            if (m_ring == null)
            {
                int s = 64;
                m_ring = new Texture2D(s, s, TextureFormat.RGBA32, false);
                Vector2 c = new Vector2((s - 1) * 0.5f, (s - 1) * 0.5f);
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), c);
                        float a = Mathf.Abs(d - s * 0.42f) < 2.2f ? 1f : 0f;
                        m_ring.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                m_ring.Apply();
                m_ring.filterMode = FilterMode.Bilinear;
            }
        }
    }

    /// <summary>Shortest path along the city's road-grid junctions, used by the GPS line.</summary>
    public static class CityPath
    {
        public static bool Find(Vector3 from, Vector3 to, List<Vector3> path)
        {
            path.Clear();
            int n = CityBuilder.Blocks + 1;
            Nearest(from, out int si, out int sj);
            Nearest(to, out int gi, out int gj);
            si = Mathf.Clamp(si, 0, n - 1);
            sj = Mathf.Clamp(sj, 0, n - 1);
            gi = Mathf.Clamp(gi, 0, n - 1);
            gj = Mathf.Clamp(gj, 0, n - 1);

            var came = new Dictionary<int, int>();
            var q = new Queue<int>();
            int start = Enc(si, sj), goal = Enc(gi, gj);
            q.Enqueue(start);
            came[start] = start;
            int[] di = { 1, -1, 0, 0 };
            int[] dj = { 0, 0, 1, -1 };
            bool found = start == goal;
            while (q.Count > 0 && !found)
            {
                int cur = q.Dequeue();
                Dec(cur, out int i, out int j);
                for (int k = 0; k < 4; k++)
                {
                    int ni = i + di[k], nj = j + dj[k];
                    if (ni < 0 || nj < 0 || ni >= n || nj >= n) continue;
                    int id = Enc(ni, nj);
                    if (came.ContainsKey(id)) continue;
                    came[id] = cur;
                    if (id == goal) { found = true; break; }
                    q.Enqueue(id);
                }
            }

            path.Add(from);
            if (found)
            {
                var stack = new List<int>();
                int at = goal;
                stack.Add(at);
                while (at != start)
                {
                    at = came[at];
                    stack.Add(at);
                }
                for (int i = stack.Count - 1; i >= 0; i--)
                {
                    Dec(stack[i], out int ii, out int jj);
                    path.Add(Traffic.Node(ii, jj));
                }
            }
            path.Add(new Vector3(to.x, 0f, to.z));
            return found || path.Count >= 2;
        }

        static int Enc(int i, int j) => i * 64 + j;
        static void Dec(int id, out int i, out int j) { i = id / 64; j = id % 64; }

        public static void Nearest(Vector3 p, out int i, out int j)
        {
            int n = CityBuilder.Blocks + 1;
            i = j = 0;
            float best = float.MaxValue;
            for (int a = 0; a < n; a++)
                for (int b = 0; b < n; b++)
                {
                    float d = Radar.Horizontal(Traffic.Node(a, b), p);
                    if (d < best) { best = d; i = a; j = b; }
                }
        }
    }
}
