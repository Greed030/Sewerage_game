using System.Collections.Generic;
using UnityEngine;

namespace Sewer
{
    /// <summary>
    /// Gives each playable character its own Y2K look on top of the shared rig:
    /// palette per material slot, a hand-drawn face (big readable eyes), body proportions and bone-attached accessories.
    /// </summary>
    public static class CharacterStyle
    {
        class Look
        {
            public string Skin;
            public Dictionary<string, string> Slots;   // material name prefix → colour
            public Vector3 Proportions = Vector3.one;
        }

        static readonly Dictionary<Ability, Look> Looks = new()
        {
            // Spike — speed skater: lime cap, light-wash baggy jeans, orange sleeves, roller wheels, chrome shades on the cap
            { Ability.Dash, new Look { Skin = "#EBD3A6", Slots = new() {
                { "CapOrange", "#B6FF2E" }, { "CapWhite", "#F5F5F5" }, { "Hair", "#3A2A1E" }, { "Jeans", "#8FB8E8" }, { "ShirtWhite", "#F4F4F4" },
                { "SleeveOrange", "#FF6A1A" }, { "ShoeOrange", "#FF6A1A" }, { "ShoeWhite", "#F5F5F5" }, { "Sole", "#B6FF2E" } } } },
            // Shade — cyber-goth: dark beanie-cap, lavender hair, black cargo, purple platforms, holo butterfly clips, choker, chain belt
            { Ability.Invisibility, new Look { Skin = "#F1DCCB", Proportions = new Vector3(0.92f, 1.06f, 0.92f), Slots = new() {
                { "CapOrange", "#2A2236" }, { "CapWhite", "#B46BFF" }, { "Hair", "#B9A2FF" }, { "Jeans", "#22202A" }, { "ShirtWhite", "#3B3A4A" },
                { "SleeveOrange", "#6B45C9" }, { "ShoeOrange", "#2A2236" }, { "ShoeWhite", "#B46BFF" }, { "Sole", "#14121A" } } } },
            // Bulldozer — bruiser: red cap, puffer vest, gold chain, huge gloves, chunky platform boots
            { Ability.Slam, new Look { Skin = "#C68A5E", Proportions = new Vector3(1.16f, 1.02f, 1.12f), Slots = new() {
                { "CapOrange", "#E0322A" }, { "CapWhite", "#FFD23A" }, { "Hair", "#1E140E" }, { "Jeans", "#2F4FA8" }, { "ShirtWhite", "#F2F2F2" },
                { "SleeveOrange", "#2F6FD6" }, { "ShoeOrange", "#E0322A" }, { "ShoeWhite", "#F5F5F5" }, { "Sole", "#2A2A2A" } } } },
            // Spark — techno raver: yellow cap, cyan hair, chrome pants, glowing headphones with antenna, glow-stick bracelets, flip phone
            { Ability.Flash, new Look { Skin = "#F5D3B5", Proportions = new Vector3(1f, 0.93f, 1f), Slots = new() {
                { "CapOrange", "#FFE14A" }, { "CapWhite", "#1FD6B4" }, { "Hair", "#2EE6D6" }, { "Jeans", "#C9D2DC" }, { "ShirtWhite", "#1A1A2A" },
                { "SleeveOrange", "#1FA58A" }, { "ShoeOrange", "#FFE14A" }, { "ShoeWhite", "#F5F5F5" }, { "Sole", "#FF4FD8" } } } },
        };

        /// <summary>Recolour the shared model's materials and put this character's face on.</summary>
        public static void Paint(CharacterDef def, GameObject inst)
        {
            var look = Looks[def.Ability];
            var face = Resources.Load<Texture2D>("Characters/Faces/Face_" + def.Name);
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;
                foreach (var m in mats)
                {
                    string n = m.name.Replace(" (Instance)", "");
                    Color? c = null;
                    if (n.StartsWith("SkinFace"))
                    {
                        if (face) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", face); m.mainTexture = face; c = Color.white; }
                        else c = Mat.Hex(look.Skin);
                    }
                    else if (n.StartsWith("Skin")) c = Mat.Hex(look.Skin);
                    else
                        foreach (var kv in look.Slots)
                            if (n.StartsWith(kv.Key)) { c = Mat.Hex(kv.Value); break; }
                    // the face sits under the cap brim in a dark sewer — let it glow softly with its own texture (skin matches)
                    if (n.StartsWith("Skin") && m.HasProperty("_EmissionColor"))
                    {
                        bool isFace = n.StartsWith("SkinFace") && face;
                        if (isFace) m.SetTexture("_EmissionMap", face);
                        m.SetColor("_EmissionColor", (isFace ? Color.white : Mat.Hex(look.Skin)) * 0.55f);
                        m.EnableKeyword("_EMISSION");
                    }
                    if (c.HasValue)
                    {
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c.Value);
                        m.color = c.Value;
                        if (n.StartsWith("Jeans") && def.Ability == Ability.Flash && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.9f);   // chrome pants
                    }
                }
                r.materials = mats;
            }
        }

        /// <summary>Own baked model: put its colour texture on every material and let it glow softly (dark sewer).</summary>
        public static void PaintOwn(CharacterDef def, GameObject inst)
        {
            var tex = Resources.Load<Texture2D>("Characters/Model_" + def.Name + "_Tex");
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;
                foreach (var m in mats)
                {
                    if (tex)
                    {
                        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                        m.mainTexture = tex;
                    }
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
                    if (tex && m.HasProperty("_EmissionColor"))
                    {
                        m.SetTexture("_EmissionMap", tex);
                        m.SetColor("_EmissionColor", Color.white * 0.3f);
                        m.EnableKeyword("_EMISSION");
                    }
                }
                r.materials = mats;
            }
        }

        // ------------------------------------------------------------------ body shape
        class Shaping { public float Head = 1, Foot = 1, Arm = 1, Hand = 1; public string[] Hide = new string[0]; }
        static readonly Dictionary<Ability, Shaping> Shapes = new()
        {
            { Ability.Dash,         new Shaping { Head = 1.05f, Foot = 1.12f } },
            { Ability.Invisibility, new Shaping { Head = 1.0f,  Foot = 1.28f, Arm = 0.94f, Hide = new[] { "Hair", "Cap" } } },        // hood instead of hair and cap
            { Ability.Slam,         new Shaping { Head = 0.9f,  Foot = 1.38f, Arm = 1.18f, Hand = 1.35f, Hide = new[] { "Hair", "Cap" } } },   // hard hat
            { Ability.Flash,        new Shaping { Head = 1.2f,  Foot = 1.15f, Arm = 0.95f, Hide = new[] { "Cap" } } },                          // chibi raver
        };

        static Dictionary<string, Transform> FindBones(GameObject inst)
        {
            var d = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name; int i = n.LastIndexOf(':'); if (i >= 0) n = n.Substring(i + 1);
                if (!d.ContainsKey(n)) d[n] = t;
            }
            return d;
        }

        /// <summary>Bone scales (head size, chunky shoes, arm bulk) and hidden mesh parts — the silhouette, not just clothes.</summary>
        static Bounds capLocal; static bool capKnown;
        public static void Shape(CharacterDef def, GameObject inst)
        {
            capKnown = false;
            var sh = Shapes[def.Ability];
            var b = FindBones(inst);
            void Sc(string n, float k) { if (b.TryGetValue(n, out var t) && Mathf.Abs(k - 1) > 0.001f) t.localScale *= k; }
            Sc("Head", sh.Head);
            Sc("Foot_L", sh.Foot); Sc("Foot_R", sh.Foot);
            Sc("UpperArm_L", sh.Arm); Sc("UpperArm_R", sh.Arm);
            Sc("Hand_L", sh.Hand / Mathf.Max(0.01f, sh.Arm)); Sc("Hand_R", sh.Hand / Mathf.Max(0.01f, sh.Arm));
            if (sh.Hide.Length == 0) return;
            // remember where the cap was (in the model's own space) before hiding it — hats are fitted to it
            var mb = new Dictionary<string, Bounds>();
            LocalBounds(inst, inst.transform, mb);
            capLocal = Union(mb, "Cap"); capKnown = capLocal.size.sqrMagnitude > 0;
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = Object.Instantiate(smr.sharedMesh);
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length && i < mesh.subMeshCount; i++)
                    foreach (var h in sh.Hide)
                        if (mats[i] && mats[i].name.StartsWith(h)) mesh.SetTriangles(new int[0], i);
                smr.sharedMesh = mesh;
            }
        }

        /// <summary>Exact bounds of the skinned mesh as it is posed now, in holder space (renderer bounds are padded).</summary>
        public static Bounds LocalBounds(GameObject inst, Transform holder, Dictionary<string, Bounds> perMaterial = null)
        {
            Bounds all = default; bool first = true;
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                smr.BakeMesh(baked, false);
                var v = baked.vertices;
                var m = holder.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                var mats = smr.sharedMaterials;
                for (int sm = 0; sm < baked.subMeshCount; sm++)
                {
                    var tris = baked.GetTriangles(sm);
                    if (tris.Length == 0) continue;
                    string mn = sm < mats.Length && mats[sm] ? mats[sm].name : "?";
                    Bounds mb = default; bool mf = true;
                    foreach (int ti in tris)
                    {
                        Vector3 p = m.MultiplyPoint3x4(v[ti]);
                        if (mf) { mb = new Bounds(p, Vector3.zero); mf = false; } else mb.Encapsulate(p);
                    }
                    if (first) { all = mb; first = false; } else all.Encapsulate(mb);
                    if (perMaterial != null)
                    {
                        if (perMaterial.TryGetValue(mn, out var old)) { old.Encapsulate(mb); perMaterial[mn] = old; } else perMaterial[mn] = mb;
                    }
                }
                Object.Destroy(baked);
            }
            if (first)   // no skinned mesh (fallback capsule)
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    var bb = new Bounds(holder.InverseTransformPoint(r.bounds.center), r.bounds.size);
                    if (first) { all = bb; first = false; } else all.Encapsulate(bb);
                }
            return all;
        }

        static Bounds Union(Dictionary<string, Bounds> d, params string[] prefixes)
        {
            Bounds r = default; bool f = true;
            foreach (var kv in d)
                foreach (var p in prefixes)
                    if (kv.Key.StartsWith(p) && !(p == "Skin" && kv.Key.StartsWith("SkinFace")))
                    { if (f) { r = kv.Value; f = false; } else r.Encapsulate(kv.Value); break; }
            return r;
        }

        // ------------------------------------------------------------------ procedural meshes (hats, hood)
        /// <summary>Double-sided sphere cap. maxPolar = how far down from the top it goes; front opening cuts a face hole.</summary>
        static Mesh Dome(float maxPolar, float openAz = 0, float openFromPolar = 180, int rings = 14, int segs = 28)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= rings; i++)
                for (int j = 0; j <= segs; j++)
                {
                    float p = maxPolar * Mathf.Deg2Rad * i / rings, a = Mathf.PI * 2 * j / segs;
                    var d = new Vector3(Mathf.Sin(p) * Mathf.Sin(a), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Cos(a));
                    v.Add(d); n.Add(d);
                }
            int w = segs + 1, half = v.Count;
            for (int i = 0; i < half; i++) { v.Add(v[i] * 0.97f); n.Add(-n[i]); }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    float pc = maxPolar * (i + 0.5f) / rings, ac = 360f * (j + 0.5f) / segs; if (ac > 180) ac -= 360;
                    if (openAz > 0 && Mathf.Abs(ac) < openAz && pc > openFromPolar) continue;
                    int a0 = i * w + j, a1 = a0 + 1, b0 = a0 + w, b1 = b0 + 1;
                    t.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                    t.AddRange(new[] { half + a0, half + a1, half + b0, half + a1, half + b1, half + b0 });
                }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        /// <summary>Double-sided sloped ring (hat brim / bucket-hat rim): inner radius 1 at y=0, outer radius at y=drop.</summary>
        static Mesh Brim(float outer, float drop, int segs = 32)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int j = 0; j <= segs; j++)
            {
                float a = Mathf.PI * 2 * j / segs; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v.Add(d); v.Add(d * outer + Vector3.up * drop);
                var nn = Vector3.Cross(d * (outer - 1) + Vector3.up * drop, Vector3.Cross(Vector3.up, d)).normalized;
                n.Add(nn); n.Add(nn);
            }
            int half = v.Count;
            for (int i = 0; i < half; i++) { v.Add(v[i] - n[i] * 0.02f); n.Add(-n[i]); }
            for (int j = 0; j < segs; j++)
            {
                int a = j * 2, b = a + 1, c = a + 2, d = a + 3;
                t.AddRange(new[] { a, c, b, b, c, d });
                t.AddRange(new[] { half + a, half + b, half + c, half + b, half + d, half + c });
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        static GameObject MeshObj(string bone, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 scale, Quaternion localRot)
        {
            var g = new GameObject(name);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            g.transform.position = holderT.TransformPoint(localPos);
            g.transform.rotation = holderT.rotation * localRot;
            g.transform.localScale = scale;
            g.transform.SetParent(B(bone) ?? holderT, true);
            return g;
        }

        // ------------------------------------------------------------------ accessories
        static Dictionary<string, Transform> bones;
        static Transform holderT;

        static Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;
        static Vector3 LP(string bone) => B(bone) ? holderT.InverseTransformPoint(B(bone).position) : Vector3.zero;

        /// <summary>A primitive placed in holder space (bind pose) and then parented to a bone, so it follows the animation.</summary>
        static GameObject Add(PrimitiveType pt, string bone, string name, Vector3 lp, Vector3 scale, Material m, Quaternion? localRot = null)
        {
            var g = Geo.Prim(pt, null, name, holderT.TransformPoint(lp), scale, m);
            g.transform.rotation = holderT.rotation * (localRot ?? Quaternion.identity);
            g.transform.SetParent(B(bone) ?? holderT, true);
            return g;
        }
        static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);

        public static void Dress(CharacterDef def, GameObject inst, Transform holder)
        {
            holderT = holder;
            bones = FindBones(inst);
            if (!B("Head") || !B("Hips")) return;
            var mb = new Dictionary<string, Bounds>();
            var all = LocalBounds(inst, holder, mb);
            Bounds cap = Union(mb, "Cap");
            if (capKnown && cap.size.sqrMagnitude <= 0)   // cap mesh was hidden: bring its remembered bounds into holder space
            {
                var m = holder.worldToLocalMatrix * inst.transform.localToWorldMatrix;
                Vector3 a = m.MultiplyPoint3x4(capLocal.min), b2 = m.MultiplyPoint3x4(capLocal.max);
                cap = new Bounds((a + b2) * 0.5f, Vector3.zero); cap.Encapsulate(a); cap.Encapsulate(b2);
            }
            Bounds face = Union(mb, "SkinFace"), sole = Union(mb, "Sole"), shoes = Union(mb, "Shoe", "Sole");
            float u = all.size.y / 1.85f;
            // head sphere: as wide as the cap, top of it at the cap's crown, front at the face
            float R = Mathf.Max(cap.extents.x, 0.12f * u);
            float hz = face.size.sqrMagnitude > 0 ? face.max.z - R * 0.95f : cap.center.z;
            Vector3 hcTop = new Vector3(0, cap.max.y - R, hz);                 // used by the hood
            float baseY = cap.min.y + R * 0.12f, crownH = cap.max.y - baseY;    // hats sit on the visor line and cover the crown
            Vector3 hc = new Vector3(0, baseY - R * 0.15f, hz);
            // hat shell that fully encloses the cap: centred between the back of the cap and the face
            float frontZ = face.size.sqrMagnitude > 0 ? face.max.z : cap.max.z;
            float hatZ = (cap.min.z + frontZ) * 0.5f, hatRZ = Mathf.Max(R, (frontZ - cap.min.z) * 0.5f) * 1.12f, hatRX = R * 1.2f, hatH = crownH * 1.25f;
            Vector3 neck = B("Neck") ? LP("Neck") : LP("Head");
            Vector3 chest = B("Chest") ? LP("Chest") : LP("Spine");
            Vector3 hips = LP("Hips");
            float shW = (B("UpperArm_L") && B("UpperArm_R")) ? Vector3.Distance(LP("UpperArm_L"), LP("UpperArm_R")) : 0.45f * u;
            float torsoZ = shW * 0.36f;   // front of the chest
            var chrome = Mat.Get(Mat.Hex("#DDE5EE"), 0.95f);
            var black = Mat.Get(Mat.Hex("#17151C"), 0.4f);

            switch (def.Ability)
            {
                case Ability.Dash:   // speed skater: shades on the cap, bolt, sweatbands, inline-skate wheels (lifted so they touch the floor)
                {
                    var lime = Mat.Get(Mat.Hex("#B6FF2E"), 0.6f, Mat.Hex("#B6FF2E") * 0.15f);
                    var orange = Mat.Get(Mat.Hex("#FF6A1A"), 0.5f);
                    var lens = Mat.Get(Mat.Hex("#FF8A3D"), 0.98f, Mat.Hex("#FF5A00") * 0.25f);
                    Vector3 sp = new Vector3(0, baseY + crownH * 0.45f, hz + R * 0.72f);
                    for (int sd = -1; sd <= 1; sd += 2)
                        Add(PrimitiveType.Sphere, "Head", "Lens", sp + new Vector3(sd * R * 0.42f, 0, 0), new Vector3(R * 0.75f, R * 0.3f, R * 0.12f), lens, E(-35, 0, 0));
                    Add(PrimitiveType.Cube, "Head", "Bridge", sp, new Vector3(R * 1.65f, R * 0.07f, R * 0.1f), chrome, E(-35, 0, 0));
                    Vector3 cf = chest + new Vector3(0, 0.02f * u, torsoZ);
                    Add(PrimitiveType.Cube, "Chest", "Bolt", cf + new Vector3(-0.02f, 0.07f, 0) * u, new Vector3(0.05f, 0.14f, 0.02f) * u, lime, E(0, 0, -25));
                    Add(PrimitiveType.Cube, "Chest", "Bolt", cf + new Vector3(0.02f, -0.06f, 0) * u, new Vector3(0.05f, 0.14f, 0.02f) * u, lime, E(0, 0, -25));
                    Add(PrimitiveType.Cube, "Chest", "Bolt", cf, new Vector3(0.1f, 0.035f, 0.02f) * u, lime);
                    foreach (var h in new[] { "Hand_L", "Hand_R" }) if (B(h)) Add(PrimitiveType.Cylinder, h, "Band", LP(h) + Vector3.up * 0.03f * u, new Vector3(0.11f, 0.03f, 0.11f) * u, lime);
                    float wr = 0.05f * u;   // wheel radius
                    foreach (var f in new[] { "Foot_L", "Foot_R" })
                    {
                        if (!B(f)) continue;
                        Vector3 fp = LP(f); float y = (sole.size.sqrMagnitude > 0 ? sole.min.y : all.min.y) - wr * 0.9f;
                        Add(PrimitiveType.Cube, f, "SkateFrame", new Vector3(fp.x, y + wr * 0.9f, fp.z + 0.05f * u), new Vector3(0.05f * u, 0.03f * u, 0.3f * u), chrome);
                        for (int w = 0; w < 4; w++)
                            Add(PrimitiveType.Cylinder, f, "Wheel", new Vector3(fp.x, y, fp.z + (-0.06f + w * 0.075f) * u), new Vector3(wr * 2, 0.012f * u, wr * 2), w % 2 == 0 ? orange : lime, E(0, 0, 90));
                    }
                    inst.transform.localPosition += Vector3.up * wr * 1.8f;   // stand on the wheels, not in the floor
                    break;
                }
                case Ability.Invisibility:   // cyber-goth: hood with cat ears, lavender bangs, holo clips, choker, chain belt, platform boots
                {
                    var hoodM = Mat.Get(Mat.Hex("#2A2236"), 0.35f);
                    var lining = Mat.Get(Mat.Hex("#6B45C9"), 0.4f);
                    var lav = Mat.Get(Mat.Hex("#B9A2FF"), 0.45f);
                    var holo = Mat.Get(Mat.Hex("#C9B6FF"), 0.98f, Mat.Hex("#7AE7FF") * 0.35f);
                    var holo2 = Mat.Get(Mat.Hex("#FFB3F0"), 0.98f, Mat.Hex("#FF6BD6") * 0.3f);
                    var purple = Mat.Get(Mat.Hex("#B46BFF"), 0.6f, Mat.Hex("#B46BFF") * 0.3f);
                    float hr = R * 1.32f;
                    Vector3 hood = hcTop + new Vector3(0, -R * 0.05f, -R * 0.12f);
                    MeshObj("Head", "Hood", Dome(128f, 62f, 38f), hoodM, hood, Vector3.one * hr, Quaternion.identity);
                    MeshObj("Head", "HoodRim", Brim(1.06f, 0, 24), lining, hood + new Vector3(0, -hr * 0.05f, hr * 0.62f), new Vector3(hr * 0.78f, hr, hr * 0.78f), E(-75, 0, 0));
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        Vector3 ear = hood + new Vector3(sd * hr * 0.55f, hr * 0.82f, -hr * 0.05f);
                        Add(PrimitiveType.Cube, "Head", "CatEar", ear, new Vector3(0.13f, 0.13f, 0.04f) * u, hoodM, E(0, 0, 45 + sd * 12));
                        Add(PrimitiveType.Cube, "Head", "CatEarIn", ear + new Vector3(0, -0.01f, 0.02f) * u, new Vector3(0.075f, 0.075f, 0.02f) * u, purple, E(0, 0, 45 + sd * 12));
                        // side locks falling out of the hood
                        Vector3 top = hcTop + new Vector3(sd * R * 0.78f, R * 0.25f, R * 0.55f);
                        Add(PrimitiveType.Capsule, "Head", "Lock", top + new Vector3(0, -R * 0.55f, 0), new Vector3(R * 0.22f, R * 0.6f, R * 0.16f), lav, E(0, 0, sd * 6));
                        // holo butterfly clip on the lock
                        Vector3 cl = top + new Vector3(sd * R * 0.12f, -R * 0.1f, R * 0.08f);
                        Add(PrimitiveType.Sphere, "Head", "Butterfly", cl + new Vector3(0, R * 0.06f, 0), new Vector3(0.06f, 0.05f, 0.012f) * u, sd < 0 ? holo : holo2, E(0, sd * 70, 25));
                        Add(PrimitiveType.Sphere, "Head", "Butterfly", cl - new Vector3(0, R * 0.06f, 0), new Vector3(0.06f, 0.05f, 0.012f) * u, sd < 0 ? holo : holo2, E(0, sd * 70, -25));
                    }
                    // bangs across the forehead
                    for (int k = -2; k <= 2; k++)
                        Add(PrimitiveType.Capsule, "Head", "Bang", hcTop + new Vector3(k * R * 0.22f, R * 0.42f, R * 0.88f), new Vector3(R * 0.2f, R * 0.32f, R * 0.12f), lav, E(-20, 0, k * 12));
                    Vector3 nk = Vector3.Lerp(neck, LP("Head"), 0.3f);
                    Add(PrimitiveType.Cylinder, "Neck", "Choker", nk, new Vector3(R * 0.95f, 0.014f * u, R * 0.85f), black);
                    Add(PrimitiveType.Sphere, "Neck", "Heart", nk + new Vector3(0, -0.025f * u, R * 0.45f), new Vector3(0.045f, 0.045f, 0.02f) * u, purple);
                    for (int k = 0; k < 10; k++)
                    {
                        float t = k / 9f;
                        Vector3 p = hips + new Vector3(shW * (0.05f + 0.38f * t), -(0.04f + Mathf.Sin(t * Mathf.PI) * 0.12f) * u, torsoZ * 0.9f * (1 - t));
                        Add(PrimitiveType.Sphere, "Hips", "Chain", p, Vector3.one * 0.032f * u, chrome);
                    }
                    break;
                }
                case Ability.Slam:   // construction bruiser: hard hat, hi-vis puffer, gold chain, big gloves, steel-toe boots
                {
                    var hat = Mat.Get(Mat.Hex("#FFC21A"), 0.85f);
                    var hiVis = Mat.Get(Mat.Hex("#FF6A1A"), 0.5f);
                    var stripe = Mat.Get(Mat.Hex("#E8F0F8"), 0.95f, new Color(0.3f, 0.32f, 0.35f));
                    var gold = Mat.Get(Mat.Hex("#FFC93A"), 0.95f, Mat.Hex("#FF9A00") * 0.15f);
                    var red = Mat.Get(Mat.Hex("#E0322A"), 0.55f);
                    var white = Mat.Get(Mat.Hex("#F5F5F5"), 0.4f);
                    float hr = hatRX, hy = hatH;
                    Vector3 hh = new Vector3(cap.center.x, baseY, hatZ);
                    MeshObj("Head", "HardHat", Dome(90f), hat, hh, new Vector3(hatRX, hatH, hatRZ), Quaternion.identity);
                    MeshObj("Head", "HatBrim", Brim(1.28f, -0.06f), hat, hh, new Vector3(hatRX, hr, hatRZ), Quaternion.identity);
                    Add(PrimitiveType.Cube, "Head", "HatRidge", hh + new Vector3(0, hy * 0.96f, 0), new Vector3(hr * 0.22f, hr * 0.14f, hr * 1.7f), hat, E(0, 0, 0));
                    Add(PrimitiveType.Sphere, "Head", "HatSticker", hh + new Vector3(hr * 0.5f, hy * 0.62f, hr * 0.5f), new Vector3(0.08f, 0.08f, 0.01f) * u, Mat.Get(Mat.Hex("#FF4FD8"), 0.6f, Mat.Hex("#FF4FD8") * 0.3f), Quaternion.LookRotation(new Vector3(0.5f, 0.6f, 0.45f)));
                    // hi-vis puffer vest: quilted rolls + reflective stripes
                    Bounds shirt = Union(mb, "Shirt");
                    if (shirt.size.sqrMagnitude <= 0) shirt = new Bounds(Vector3.Lerp(hips, chest, 0.6f), new Vector3(shW, 0.4f * u, shW * 0.7f));
                    float vx = shirt.size.x * 1.18f, vz = shirt.size.z * 1.25f;
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 p = new Vector3(shirt.center.x, Mathf.Lerp(shirt.min.y + 0.05f * u, shirt.max.y - 0.07f * u, k / 3f), shirt.center.z);
                        Add(PrimitiveType.Sphere, k < 2 ? "Spine" : "Chest", "Puffer", p, new Vector3(vx, 0.16f * u, vz), hiVis);
                    }
                    for (int k = 0; k < 2; k++)
                        Add(PrimitiveType.Cylinder, k == 0 ? "Spine" : "Chest", "Reflect", new Vector3(shirt.center.x, Mathf.Lerp(shirt.min.y, shirt.max.y, 0.3f + k * 0.35f), shirt.center.z), new Vector3(vx * 1.02f, 0.016f * u, vz * 1.02f), stripe);
                    for (int k = 0; k < 10; k++)
                    {
                        float a = Mathf.Lerp(-70f, 70f, k / 9f) * Mathf.Deg2Rad;
                        Vector3 p = neck + new Vector3(Mathf.Sin(a) * R * 0.8f, -Mathf.Cos(a) * 0.1f * u, Mathf.Cos(a) * R * 0.75f);
                        Add(PrimitiveType.Sphere, "Chest", "Chain", p, Vector3.one * 0.038f * u, gold);
                    }
                    Add(PrimitiveType.Cylinder, "Chest", "Medallion", neck + new Vector3(0, -0.17f * u, R * 0.8f), new Vector3(0.11f, 0.012f, 0.11f) * u, gold, E(90, 0, 0));
                    foreach (var h in new[] { "Hand_L", "Hand_R" })
                        if (B(h)) { Add(PrimitiveType.Sphere, h, "Glove", LP(h), Vector3.one * 0.16f * u, red); Add(PrimitiveType.Cylinder, h, "Cuff", LP(h) + Vector3.up * 0.075f * u, new Vector3(0.13f, 0.03f, 0.13f) * u, white); }
                    // steel toe caps on the (scaled-up) boots
                    foreach (var f in new[] { "Foot_L", "Foot_R" })
                        if (B(f)) Add(PrimitiveType.Sphere, f, "SteelToe", new Vector3(LP(f).x, shoes.min.y + 0.06f * u, shoes.max.z - 0.07f * u), new Vector3(0.13f, 0.09f, 0.12f) * u, chrome);
                    break;
                }
                case Ability.Flash:   // techno raver: fuzzy bucket hat, glowing headphones + antenna, glow sticks, flip phone
                {
                    var bucket = Mat.Get(Mat.Hex("#FF8FD8"), 0.2f);
                    var bucketBand = Mat.Get(Mat.Hex("#1FD6B4"), 0.6f, Mat.Hex("#1FD6B4") * 0.4f);
                    var cyan = Mat.Get(Mat.Hex("#1FD6B4"), 0.8f, Mat.Hex("#1FD6B4") * 0.6f);
                    var yellow = Mat.Get(Mat.Hex("#FFE14A"), 0.6f, Mat.Hex("#FFE14A") * 0.8f);
                    var pink = Mat.Get(Mat.Hex("#FF4FD8"), 0.6f, Mat.Hex("#FF4FD8") * 0.9f);
                    var shell = Mat.Get(Mat.Hex("#EAF6FF"), 0.95f);
                    float hr = hatRX, hy = hatH;
                    Vector3 bh = new Vector3(cap.center.x, baseY + R * 0.18f, hatZ);
                    MeshObj("Head", "BucketHat", Dome(90f), bucket, bh, new Vector3(hatRX, hatH, hatRZ), Quaternion.identity);
                    MeshObj("Head", "BucketBrim", Brim(1.42f, -0.16f), bucket, bh, new Vector3(hatRX, hr, hatRZ), Quaternion.identity);
                    MeshObj("Head", "BucketBand", Brim(1.01f, 0.18f), bucketBand, bh + Vector3.up * hr * 0.02f, new Vector3(hatRX, hr, hatRZ), Quaternion.identity);
                    for (int k = 0; k < 6; k++)   // smiley / star pins
                    {
                        float a = k * 60f * Mathf.Deg2Rad;
                        Vector3 d = new Vector3(Mathf.Sin(a), 0.55f, Mathf.Cos(a)).normalized;
                        Add(PrimitiveType.Sphere, "Head", "Pin", bh + Vector3.Scale(d, new Vector3(hatRX, hy, hatRZ)), new Vector3(0.05f, 0.05f, 0.012f) * u, k % 2 == 0 ? yellow : cyan, Quaternion.LookRotation(d));
                    }
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        Vector3 p = hc + new Vector3(sd * R * 1.0f, -R * 0.1f, 0);
                        Add(PrimitiveType.Cylinder, "Head", "Cup", p, new Vector3(R * 0.8f, 0.06f * u, R * 0.8f), shell, E(0, 0, 90));
                        Add(PrimitiveType.Cylinder, "Head", "CupGlow", p + new Vector3(sd * 0.06f * u, 0, 0), new Vector3(R * 0.58f, 0.01f * u, R * 0.58f), sd < 0 ? cyan : pink, E(0, 0, 90));
                    }
                    Vector3 ant = hc + new Vector3(R * 1.05f, R * 0.1f, 0);
                    Add(PrimitiveType.Cylinder, "Head", "Antenna", ant + new Vector3(0.04f, 0.2f, 0) * u, new Vector3(0.015f, 0.2f, 0.015f) * u, chrome, E(0, 0, -12));
                    Add(PrimitiveType.Sphere, "Head", "AntennaStar", ant + new Vector3(0.08f, 0.42f, 0) * u, Vector3.one * 0.08f * u, yellow);
                    foreach (var h in new[] { "Hand_L", "Hand_R" })
                        if (B(h)) for (int k = 0; k < 3; k++)
                                Add(PrimitiveType.Cylinder, h, "GlowStick", LP(h) + Vector3.up * (0.03f + k * 0.032f) * u, new Vector3(0.1f, 0.01f, 0.1f) * u, k == 1 ? pink : k == 0 ? cyan : yellow);
                    Vector3 hp = hips + new Vector3(shW * 0.45f, 0, 0.03f * u);
                    Add(PrimitiveType.Cube, "Hips", "Phone", hp, new Vector3(0.05f, 0.1f, 0.025f) * u, Mat.Get(Mat.Hex("#FF4FD8"), 0.9f));
                    Add(PrimitiveType.Cube, "Hips", "PhoneScreen", hp + new Vector3(0, 0.02f, 0.014f) * u, new Vector3(0.035f, 0.04f, 0.005f) * u, cyan);
                    Add(PrimitiveType.Sphere, "Chest", "BackStar", chest + new Vector3(0, 0, -torsoZ), new Vector3(0.13f, 0.13f, 0.02f) * u, yellow);
                    break;
                }
            }
            holder.localScale = Vector3.Scale(holder.localScale, Looks[def.Ability].Proportions);
        }
    }
}
