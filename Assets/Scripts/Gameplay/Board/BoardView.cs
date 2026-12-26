using System.Collections.Generic;
using UnityEngine;
using RaoCuu.Core;

namespace RaoCuu.Gameplay
{
    /// <summary>
    /// Vẽ lưới, cừu và hàng rào từ <see cref="BoardModel"/>. Để trống các prefab thì dùng hình tạm
    /// (ô vuông, hình tròn) tạo bằng code nên chạy được ngay khi chưa có art.
    /// Quy ước prefab: sprite 1x1 đơn vị Unity = 1 ô, view sẽ nhân theo Cell Size.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoardView : MonoBehaviour
    {
        [Header("Prefab (tuỳ chọn, để trống sẽ dùng hình tạm)")]
        [SerializeField] SpriteRenderer cellPrefab;
        [SerializeField] SpriteRenderer fencePrefab;
        [SerializeField] GameObject sheepPrefab;

        [Header("Kích thước")]
        [SerializeField] float cellSize = 1f;
        [SerializeField, Range(0.05f, 0.4f)] float fenceThickness = 0.12f;

        [Header("Màu ô")]
        [SerializeField] Color cellColorA = new Color(0.62f, 0.82f, 0.45f);
        [SerializeField] Color cellColorB = new Color(0.56f, 0.76f, 0.40f);
        [Tooltip("Màu pha vào ô đất đã có đúng 1 cừu.")]
        [SerializeField] Color happyColor = new Color(0.45f, 0.92f, 0.60f);
        [Tooltip("Màu pha vào ô đất không có cừu nào.")]
        [SerializeField] Color emptyColor = new Color(0.90f, 0.55f, 0.45f);
        [SerializeField, Range(0f, 1f)] float happyBlend = 0.45f;
        [SerializeField, Range(0f, 1f)] float emptyBlend = 0.45f;

        [Header("Màu rào và cừu")]
        [SerializeField] Color fenceColor = new Color(0.55f, 0.35f, 0.18f);
        [SerializeField] Color borderColor = new Color(0.33f, 0.21f, 0.10f);
        [SerializeField] Color ghostColor = new Color(0.55f, 0.35f, 0.18f, 0.35f);
        [Tooltip("Chỉ áp dụng cho cừu hình tạm. Cừu từ prefab giữ nguyên màu.")]
        [SerializeField] Color sheepColor = Color.white;
        [SerializeField] Color sheepHeadColor = new Color(0.22f, 0.20f, 0.20f);

        [SerializeField] Color wolfColor = new Color(0.45f, 0.46f, 0.52f);
        [SerializeField] Color wolfHeadColor = new Color(0.30f, 0.30f, 0.36f);

        [Header("Material (tuỳ chọn)")]
        [Tooltip("Gán Sprite-Unlit-Default nếu hình bị đen vì thiếu Global Light 2D.")]
        [SerializeField] Material spriteMaterial;

        [Header("Camera")]
        [SerializeField] Camera fitCamera;
        [Tooltip("Khoảng đệm quanh bàn chơi, tính theo ô.")]
        [SerializeField] float cameraPadding = 0.75f;
        [Tooltip("Chừa chỗ phía trên cho HUD, tính theo ô.")]
        [SerializeField] float topReserve = 1.5f;
        [Tooltip("Chừa chỗ phía dưới cho nút bấm, tính theo ô.")]
        [SerializeField] float bottomReserve = 1.5f;

        sealed class SheepVisual
        {
            public int X;
            public int Y;
            public SpriteRenderer[] Wool; // null nếu dùng prefab
            public SheepIdle Idle;
            public Color Coat;
        }

        BoardModel model;
        Transform cellsRoot;
        Transform fencesRoot;
        Transform sheepRoot;
        SpriteRenderer[,] cellRenderers;
        readonly Dictionary<Edge, SpriteRenderer> edgeRenderers = new Dictionary<Edge, SpriteRenderer>();
        readonly List<SheepVisual> sheepVisuals = new List<SheepVisual>();
        readonly HashSet<Edge> shownFences = new HashSet<Edge>();
        Edge? hoverEdge;
        SpriteRenderer guide;
        bool dirty;
        float lastAspect;

        public float CellSize => cellSize;
        public BoardModel Model => model;

        Vector2 Origin => model == null
            ? Vector2.zero
            : new Vector2(-model.Width, -model.Height) * 0.5f * cellSize;

        void Awake()
        {
            if (fitCamera == null) fitCamera = Camera.main;
        }

        void OnDestroy()
        {
            Clear();
        }

        void LateUpdate()
        {
            if (model == null) return;

            if (fitCamera != null && !Mathf.Approximately(fitCamera.aspect, lastAspect))
                FitCamera();

            if (dirty) Refresh();

            // Vạch hướng dẫn nhấp nháy
            if (guide != null && guide.enabled)
                guide.color = new Color(1f, 0.9f, 0.2f, 0.35f + 0.55f * Mathf.PingPong(Time.time * 1.8f, 1f));
        }

        // ---------- Dựng và dọn ----------

        public void Build(BoardModel newModel)
        {
            Clear();
            model = newModel;
            if (model == null) return;

            model.Changed += OnModelChanged;
            model.SheepMoved += OnSheepMoved;

            cellsRoot = NewRoot("Cells");
            fencesRoot = NewRoot("Fences");
            sheepRoot = NewRoot("Sheep");

            BuildCells();
            BuildEdges();
            BuildSheep();

            FitCamera();
            Refresh();
        }

        public void Clear()
        {
            if (model != null)
            {
                model.Changed -= OnModelChanged;
                model.SheepMoved -= OnSheepMoved;
                model = null;
            }

            if (cellsRoot != null) Destroy(cellsRoot.gameObject);
            if (fencesRoot != null) Destroy(fencesRoot.gameObject);
            if (sheepRoot != null) Destroy(sheepRoot.gameObject);
            cellsRoot = fencesRoot = sheepRoot = null;

            cellRenderers = null;
            edgeRenderers.Clear();
            shownFences.Clear();
            sheepVisuals.Clear();
            hoverEdge = null;
            guide = null; // đã bị hủy cùng fencesRoot
            dirty = false;
        }

        Transform NewRoot(string rootName)
        {
            var go = new GameObject(rootName);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        void BuildCells()
        {
            cellRenderers = new SpriteRenderer[model.Width, model.Height];
            for (int x = 0; x < model.Width; x++)
            {
                for (int y = 0; y < model.Height; y++)
                {
                    var sr = SpawnSprite(cellPrefab, cellsRoot, $"Cell_{x}_{y}");
                    sr.transform.localPosition = GridToLocal(new Vector2(x + 0.5f, y + 0.5f));
                    sr.transform.localScale = new Vector3(cellSize, cellSize, 1f);
                    sr.sortingOrder = 0;
                    cellRenderers[x, y] = sr;
                }
            }
        }

        void BuildEdges()
        {
            for (int x = 0; x <= model.Width; x++)
                for (int y = 0; y < model.Height; y++)
                    CreateEdge(new Edge(EdgeKind.Vertical, x, y));

            for (int x = 0; x < model.Width; x++)
                for (int y = 0; y <= model.Height; y++)
                    CreateEdge(new Edge(EdgeKind.Horizontal, x, y));
        }

        void CreateEdge(Edge e)
        {
            var sr = SpawnSprite(fencePrefab, fencesRoot, "Fence_" + e);
            float t = fenceThickness;

            Vector2 center;
            Vector2 size;
            if (e.Kind == EdgeKind.Vertical)
            {
                center = new Vector2(e.X, e.Y + 0.5f);
                size = new Vector2(t, 1f + t);
            }
            else
            {
                center = new Vector2(e.X + 0.5f, e.Y);
                size = new Vector2(1f + t, t);
            }

            sr.transform.localPosition = GridToLocal(center);
            sr.transform.localScale = new Vector3(size.x * cellSize, size.y * cellSize, 1f);
            sr.sortingOrder = model.IsBorder(e) ? 6 : 5;
            edgeRenderers[e] = sr;
        }

        void BuildSheep()
        {
            for (int x = 0; x < model.Width; x++)
            {
                for (int y = 0; y < model.Height; y++)
                {
                    if (!model.HasSheep(x, y)) continue;

                    GameObject go;
                    SpriteRenderer[] wool = null;

                    bool wolf = model.IsWolf(x, y);
                    Color coat = wolf ? wolfColor : sheepColor;

                    if (sheepPrefab != null && !wolf)
                    {
                        go = Instantiate(sheepPrefab, sheepRoot);
                        foreach (var r in go.GetComponentsInChildren<SpriteRenderer>())
                        {
                            r.sortingOrder = 10;
                            if (spriteMaterial != null) r.sharedMaterial = spriteMaterial;
                        }
                    }
                    else
                    {
                        go = CreatePlaceholderSheep(sheepRoot, coat, wolf ? wolfHeadColor : sheepHeadColor, out wool);
                        if (wolf) AddWolfFace(go.transform);
                    }

                    go.name = $"Sheep_{x}_{y}";
                    go.transform.localPosition = GridToLocal(new Vector2(x + 0.5f, y + 0.5f));
                    go.transform.localScale = Vector3.one * cellSize;
                    var idle = go.AddComponent<SheepIdle>();
                    idle.Init(cellSize);
                    sheepVisuals.Add(new SheepVisual { X = x, Y = y, Wool = wool, Idle = idle, Coat = coat });
                }
            }
        }

        GameObject CreatePlaceholderSheep(Transform parent, Color coat, Color headColor, out SpriteRenderer[] wool)
        {
            var root = new GameObject("Sheep");
            root.transform.SetParent(parent, false);
            var t = root.transform;

            // Hai chân
            AddDot(t, "LegL", -0.14f, -0.26f, 0.11f, headColor, 9);
            AddDot(t, "LegR", 0.10f, -0.26f, 0.11f, headColor, 9);

            // Lông: nhiều hình tròn chồng nhau cho ra dáng xù
            wool = new[]
            {
                AddDot(t, "Wool0", -0.04f, -0.02f, 0.52f, coat, 10),
                AddDot(t, "Wool1", -0.24f, 0.02f, 0.28f, coat, 10),
                AddDot(t, "Wool2", -0.12f, 0.17f, 0.30f, coat, 10),
                AddDot(t, "Wool3", 0.10f, 0.15f, 0.28f, coat, 10),
                AddDot(t, "Wool4", -0.14f, -0.15f, 0.28f, coat, 10),
                AddDot(t, "Wool5", 0.09f, -0.14f, 0.28f, coat, 10),
            };

            // Đầu và mắt
            AddDot(t, "Head", 0.24f, 0.06f, 0.30f, headColor, 11);
            AddDot(t, "EyeL", 0.21f, 0.10f, 0.07f, Color.white, 12);
            AddDot(t, "EyeR", 0.31f, 0.10f, 0.07f, Color.white, 12);

            return root;
        }

        // Hai tai nhọn, đuôi và mắt vàng để phân biệt sói với cừu
        void AddWolfFace(Transform t)
        {
            foreach (float x in new[] { 0.16f, 0.32f })
            {
                var ear = AddDot(t, "Ear", x, 0.23f, 0.11f, wolfHeadColor, 11);
                ear.transform.localScale = new Vector3(0.08f, 0.18f, 1f);
            }
            var tail = AddDot(t, "Tail", -0.32f, 0.08f, 0.2f, wolfHeadColor, 9);
            tail.transform.localScale = new Vector3(0.26f, 0.12f, 1f);
            AddDot(t, "WolfEyeL", 0.21f, 0.10f, 0.075f, new Color(1f, 0.82f, 0.1f), 13);
            AddDot(t, "WolfEyeR", 0.31f, 0.10f, 0.075f, new Color(1f, 0.82f, 0.1f), 13);
        }

        SpriteRenderer AddDot(Transform parent, string dotName, float x, float y, float size, Color color, int order)
        {
            var sr = NewSprite(parent, dotName, PlaceholderSprites.Circle);
            sr.transform.localPosition = new Vector3(x, y, 0f);
            sr.transform.localScale = Vector3.one * size;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        void PlayFenceEffect(SpriteRenderer fence)
        {
            var pop = fence.GetComponent<FencePop>();
            if (pop == null) pop = fence.gameObject.AddComponent<FencePop>();
            pop.Play();

            for (int i = 0; i < 6; i++)
            {
                var dust = NewSprite(fencesRoot, "Dust", PlaceholderSprites.Circle);
                dust.transform.localPosition = fence.transform.localPosition;
                dust.color = new Color(0.93f, 0.87f, 0.70f, 0.9f);
                dust.sortingOrder = 8;
                dust.gameObject.AddComponent<DustPuff>().Init(cellSize);
            }
        }

        /// <summary>Cho cả đàn nhảy mừng (gọi khi giải xong level).</summary>
        public void Cheer()
        {
            foreach (var sheep in sheepVisuals)
                if (sheep.Idle != null) sheep.Idle.Cheer();
        }

        SpriteRenderer SpawnSprite(SpriteRenderer prefab, Transform parent, string spriteName)
        {
            if (prefab == null)
                return NewSprite(parent, spriteName, PlaceholderSprites.Square);

            var sr = Instantiate(prefab, parent);
            sr.name = spriteName;
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            return sr;
        }

        SpriteRenderer NewSprite(Transform parent, string spriteName, Sprite sprite)
        {
            var go = new GameObject(spriteName);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            return sr;
        }

        // ---------- Cập nhật hình ảnh ----------

        void OnModelChanged() => dirty = true;

        void OnSheepMoved((int x, int y) from, (int x, int y) to)
        {
            var sheep = sheepVisuals.Find(s => s.X == from.x && s.Y == from.y);
            if (sheep == null) return;

            sheep.X = to.x;
            sheep.Y = to.y;
            sheep.Idle.MoveTo(GridToLocal(new Vector2(to.x + 0.5f, to.y + 0.5f)));
            dirty = true;
        }

        /// <summary>Vẽ lại ngay lập tức (bình thường view tự vẽ lại ở cuối frame khi model đổi).</summary>
        public void Refresh()
        {
            dirty = false;
            if (model == null) return;

            foreach (var pair in edgeRenderers)
            {
                var edge = pair.Key;
                var sr = pair.Value;

                if (model.IsBorder(edge))
                {
                    sr.enabled = true;
                    sr.color = borderColor;
                }
                else if (model.HasFence(edge))
                {
                    sr.enabled = true;
                    sr.color = fenceColor;
                    if (shownFences.Add(edge)) PlayFenceEffect(sr);
                }
                else if (hoverEdge.HasValue && hoverEdge.Value.Equals(edge))
                {
                    sr.enabled = true;
                    sr.color = ghostColor;
                }
                else
                {
                    sr.enabled = false;
                }
            }

            // Rào đã gỡ thì quên đi, để lần đặt lại vẫn có hiệu ứng
            shownFences.RemoveWhere(e => !model.HasFence(e));

            var regions = model.Analyze();

            for (int x = 0; x < model.Width; x++)
            {
                for (int y = 0; y < model.Height; y++)
                {
                    int sheepInRegion = regions.SheepPerRegion[regions.RegionOf[x, y]];
                    Color c = ((x + y) & 1) == 0 ? cellColorA : cellColorB;

                    if (sheepInRegion == 1) c = Color.Lerp(c, happyColor, happyBlend);
                    else if (sheepInRegion == 0) c = Color.Lerp(c, emptyColor, emptyBlend);

                    cellRenderers[x, y].color = c;
                }
            }

            foreach (var sheep in sheepVisuals)
            {
                if (sheep.Wool == null) continue;
                bool happy = regions.SheepPerRegion[regions.RegionOf[sheep.X, sheep.Y]] == 1;
                Color woolColor = happy ? sheep.Coat : Color.Lerp(sheep.Coat, Color.gray, 0.18f);
                foreach (var r in sheep.Wool) r.color = woolColor;
            }
        }

        /// <summary>Hiện bóng mờ ở cạnh đang trỏ tới (dùng cho chuột). Truyền null để tắt.</summary>
        public void SetHoverEdge(Edge? edge)
        {
            if (hoverEdge.HasValue == edge.HasValue &&
                (!edge.HasValue || hoverEdge.Value.Equals(edge.Value)))
                return;

            hoverEdge = edge;
            dirty = true;
        }

        /// <summary>Làm nhấp nháy cạnh nên đặt rào (dùng cho hướng dẫn). Truyền null để tắt.</summary>
        public void SetGuideEdge(Edge? edge)
        {
            if (!edge.HasValue || !edgeRenderers.TryGetValue(edge.Value, out var target))
            {
                if (guide != null) guide.enabled = false;
                return;
            }

            if (guide == null) guide = NewSprite(fencesRoot, "Guide", PlaceholderSprites.Square);
            guide.enabled = true;
            guide.sortingOrder = 7;
            guide.transform.localPosition = target.transform.localPosition;
            guide.transform.localScale = target.transform.localScale;
        }

        // ---------- Tọa độ ----------

        Vector2 GridToLocal(Vector2 grid) => Origin + grid * cellSize;

        /// <summary>Tọa độ thế giới sang tọa độ lưới (ô (x, y) chiếm [x, x+1) x [y, y+1)).</summary>
        public Vector2 WorldToGrid(Vector3 world)
        {
            if (model == null) return new Vector2(-1f, -1f);
            Vector3 local = transform.InverseTransformPoint(world);
            return (new Vector2(local.x, local.y) - Origin) / cellSize;
        }

        public Vector3 GridToWorld(Vector2 grid)
        {
            return transform.TransformPoint(GridToLocal(grid));
        }

        // ---------- Camera ----------

        /// <summary>Co giãn camera orthographic để vừa bàn chơi ở mọi tỉ lệ màn hình.</summary>
        public void FitCamera()
        {
            if (fitCamera == null || model == null || !fitCamera.orthographic) return;

            lastAspect = fitCamera.aspect;

            float totalW = model.Width * cellSize + 2f * cameraPadding;
            float totalH = model.Height * cellSize + 2f * cameraPadding + topReserve + bottomReserve;
            float size = Mathf.Max(totalH * 0.5f, totalW * 0.5f / lastAspect);

            fitCamera.orthographicSize = size;

            Vector3 center = transform.position;
            Vector3 p = fitCamera.transform.position;
            p.x = center.x;
            p.y = center.y + (topReserve - bottomReserve) * 0.5f;
            fitCamera.transform.position = p;
        }
    }

    /// <summary>Sprite tạm tạo bằng code để chạy thử khi chưa có art.</summary>
    static class PlaceholderSprites
    {
        static Sprite square;
        static Sprite circle;

        public static Sprite Square
        {
            get
            {
                if (square == null) square = MakeSquare();
                return square;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle == null) circle = MakeCircle();
                return circle;
            }
        }

        static Sprite MakeSquare()
        {
            const int size = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply();

            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        static Sprite MakeCircle()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float radius = size * 0.5f - 1f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
