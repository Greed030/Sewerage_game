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
            { Ability.Invisibility, new Look { Skin = "#F1DCCB", Proportions = new Vector3(0.94f, 1.02f, 0.94f), Slots = new() {
                { "CapOrange", "#2A2236" }, { "CapWhite", "#B46BFF" }, { "Hair", "#B9A2FF" }, { "Jeans", "#22202A" }, { "ShirtWhite", "#3B3A4A" },
                { "SleeveOrange", "#6B45C9" }, { "ShoeOrange", "#2A2236" }, { "ShoeWhite", "#B46BFF" }, { "Sole", "#14121A" } } } },
            // Bulldozer — bruiser: red cap, puffer vest, gold chain, huge gloves, chunky platform boots
            { Ability.Slam, new Look { Skin = "#C68A5E", Proportions = new Vector3(1.12f, 1f, 1.1f), Slots = new() {
                { "CapOrange", "#E0322A" }, { "CapWhite", "#FFD23A" }, { "Hair", "#1E140E" }, { "Jeans", "#2F4FA8" }, { "ShirtWhite", "#F2F2F2" },
                { "SleeveOrange", "#2F6FD6" }, { "ShoeOrange", "#E0322A" }, { "ShoeWhite", "#F5F5F5" }, { "Sole", "#2A2A2A" } } } },
            // Spark — techno raver: yellow cap, cyan hair, chrome pants, glowing headphones with antenna, glow-stick bracelets, flip phone
            { Ability.Flash, new Look { Skin = "#F5D3B5", Slots = new() {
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

        // ------------------------------------------------------------------ accessories
        static Dictionary<string, Transform> bones;
        static Transform holderT;
        static Vector3 Fw => holderT.forward;
        static Vector3 Rt => holderT.right;

        static Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;

        /// <summary>A primitive placed in world space (bind pose) and then parented to a bone, so it follows the animation.</summary>
        static GameObject Add(PrimitiveType pt, string bone, string name, Vector3 pos, Vector3 scale, Material m, Quaternion? rot = null)
        {
            var parent = B(bone) ?? holderT;
            var g = Geo.Prim(pt, null, name, pos, scale, m);
            g.transform.rotation = rot ?? holderT.rotation;
            g.transform.SetParent(parent, true);
            return g;
        }
        static Quaternion Along(Vector3 dir) => Quaternion.FromToRotation(Vector3.up, dir.normalized);

        public static void Dress(CharacterDef def, GameObject inst, Transform holder)
        {
            holderT = holder;
            bones = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name; int i = n.LastIndexOf(':'); if (i >= 0) n = n.Substring(i + 1);
                if (!bones.ContainsKey(n)) bones[n] = t;
            }
            var head = B("Head"); var neck = B("Neck"); var chest = B("Chest") ?? B("Spine"); var hips = B("Hips");
            if (!head || !chest || !hips) return;

            // overall bounds in bind pose → head sphere estimate
            Bounds bb = default; bool first = true;
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) { if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
            float height = bb.size.y;
            Vector3 up = holder.up;
            float headH = bb.max.y - head.position.y;
            float hr = Mathf.Clamp(headH * 0.42f, height * 0.08f, height * 0.2f);           // head radius
            Vector3 hc = head.position + up * headH * 0.42f;                                 // head centre
            Vector3 neckP = neck ? neck.position : head.position;
            float shoulderW = (B("UpperArm_L") && B("UpperArm_R")) ? Vector3.Distance(B("UpperArm_L").position, B("UpperArm_R").position) : height * 0.25f;
            Vector3 chestP = chest.position;
            float u = height / 1.85f;   // 1 unit ≈ this character's scale

            var chrome = Mat.Get(Mat.Hex("#DDE5EE"), 0.95f);
            var black = Mat.Get(Mat.Hex("#17151C"), 0.4f);

            switch (def.Ability)
            {
                case Ability.Dash:
                {
                    var lime = Mat.Get(Mat.Hex("#B6FF2E"), 0.6f, Mat.Hex("#B6FF2E") * 0.15f);
                    var orange = Mat.Get(Mat.Hex("#FF6A1A"), 0.5f);
                    var lens = Mat.Get(Mat.Hex("#FF8A3D"), 0.98f, Mat.Hex("#FF5A00") * 0.25f);
                    // wrap-around shades pushed up on the cap
                    Vector3 sh = hc + up * hr * 0.75f + Fw * hr * 0.55f;
                    var shRot = Quaternion.AngleAxis(-25f, Rt) * holder.rotation;
                    for (int sd = -1; sd <= 1; sd += 2)
                        Add(PrimitiveType.Sphere, "Head", "Lens", sh + Rt * sd * hr * 0.42f, new Vector3(hr * 0.75f, hr * 0.32f, hr * 0.12f), lens, shRot);
                    Add(PrimitiveType.Cube, "Head", "Bridge", sh, new Vector3(hr * 1.6f, hr * 0.07f, hr * 0.1f), chrome, shRot);
                    // lightning bolt on the chest
                    Vector3 cf = chestP + Fw * shoulderW * 0.33f + up * 0.02f * u;
                    Add(PrimitiveType.Cube, "Chest", "Bolt", cf + up * 0.07f * u - Rt * 0.02f * u, new Vector3(0.05f, 0.14f, 0.02f) * u, lime, Quaternion.AngleAxis(-25f, Fw) * holder.rotation);
                    Add(PrimitiveType.Cube, "Chest", "Bolt", cf - up * 0.06f * u + Rt * 0.02f * u, new Vector3(0.05f, 0.14f, 0.02f) * u, lime, Quaternion.AngleAxis(-25f, Fw) * holder.rotation);
                    Add(PrimitiveType.Cube, "Chest", "Bolt", cf, new Vector3(0.1f, 0.035f, 0.02f) * u, lime, holder.rotation);
                    // sweatbands
                    foreach (var h in new[] { "Hand_L", "Hand_R" }) if (B(h)) Add(PrimitiveType.Cylinder, h, "Band", B(h).position + up * 0.02f * u, new Vector3(0.11f, 0.03f, 0.11f) * u, lime);
                    // roller-skate wheels
                    foreach (var f in new[] { "Foot_L", "Foot_R" })
                    {
                        var ft = B(f); if (!ft) continue;
                        Vector3 g0 = new Vector3(ft.position.x, bb.min.y, ft.position.z);
                        for (int w = 0; w < 4; w++)
                            Add(PrimitiveType.Cylinder, f, "Wheel", g0 + Fw * (-0.06f + w * 0.07f) * u + up * 0.025f * u, new Vector3(0.055f, 0.012f, 0.055f) * u, w % 2 == 0 ? orange : lime, Quaternion.AngleAxis(90f, Fw) * holder.rotation);
                    }
                    break;
                }
                case Ability.Invisibility:
                {
                    var holo = Mat.Get(Mat.Hex("#C9B6FF"), 0.98f, Mat.Hex("#7AE7FF") * 0.35f);
                    var holo2 = Mat.Get(Mat.Hex("#FFB3F0"), 0.98f, Mat.Hex("#FF6BD6") * 0.3f);
                    var purple = Mat.Get(Mat.Hex("#B46BFF"), 0.6f, Mat.Hex("#B46BFF") * 0.3f);
                    // holographic butterfly clips in the hair
                    for (int k = 0; k < 3; k++)
                    {
                        float a = (k - 1) * 35f;
                        Vector3 side = Quaternion.AngleAxis(a, up) * Rt * (k == 1 ? -1 : 1);
                        Vector3 p = hc + side * hr * 0.95f + up * hr * (0.25f + k * 0.12f) - Fw * hr * 0.1f;
                        var rot = Quaternion.LookRotation(side, up);
                        Add(PrimitiveType.Sphere, "Head", "Butterfly", p + rot * new Vector3(-0.045f, 0.02f, 0) * u, new Vector3(0.08f, 0.06f, 0.015f) * u, k == 1 ? holo2 : holo, rot * Quaternion.Euler(0, 0, 25f));
                        Add(PrimitiveType.Sphere, "Head", "Butterfly", p + rot * new Vector3(0.045f, 0.02f, 0) * u, new Vector3(0.08f, 0.06f, 0.015f) * u, k == 1 ? holo2 : holo, rot * Quaternion.Euler(0, 0, -25f));
                        Add(PrimitiveType.Capsule, "Head", "ClipBody", p, new Vector3(0.015f, 0.035f, 0.015f) * u, black, rot);
                    }
                    // cat ears on the beanie
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        Vector3 p = hc + up * hr * 1.05f + Rt * sd * hr * 0.55f;
                        Add(PrimitiveType.Cube, "Head", "CatEar", p, new Vector3(0.09f, 0.09f, 0.03f) * u, Mat.Get(Mat.Hex("#2A2236"), 0.4f), Quaternion.AngleAxis(45f + sd * 10f, Fw) * holder.rotation);
                        Add(PrimitiveType.Cube, "Head", "CatEarIn", p + Fw * 0.012f * u, new Vector3(0.05f, 0.05f, 0.02f) * u, purple, Quaternion.AngleAxis(45f + sd * 10f, Fw) * holder.rotation);
                    }
                    // choker with a heart
                    Vector3 nk = Vector3.Lerp(neckP, head.position, 0.3f);
                    Add(PrimitiveType.Cylinder, "Neck", "Choker", nk, new Vector3(hr * 0.95f, 0.012f * u, hr * 0.85f), black);
                    Add(PrimitiveType.Sphere, "Neck", "Heart", nk + Fw * hr * 0.45f - up * 0.02f * u, new Vector3(0.04f, 0.04f, 0.02f) * u, purple);
                    // chain belt hanging off the hip
                    for (int k = 0; k < 9; k++)
                    {
                        float t = k / 8f;
                        Vector3 p = hips.position + Fw * shoulderW * 0.3f * (1 - t) + Rt * shoulderW * (0.1f + 0.35f * t) - up * (0.05f + Mathf.Sin(t * Mathf.PI) * 0.12f) * u;
                        Add(PrimitiveType.Sphere, "Hips", "Chain", p, Vector3.one * 0.03f * u, chrome);
                    }
                    break;
                }
                case Ability.Slam:
                {
                    var red = Mat.Get(Mat.Hex("#E0322A"), 0.55f);
                    var gold = Mat.Get(Mat.Hex("#FFC93A"), 0.95f, Mat.Hex("#FF9A00") * 0.15f);
                    var white = Mat.Get(Mat.Hex("#F5F5F5"), 0.4f);
                    // puffer vest: quilted rings around the torso
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = Vector3.Lerp(hips.position, chestP, 0.35f + k * 0.32f) + up * 0.02f * u;
                        Add(PrimitiveType.Sphere, k < 2 ? "Spine" : "Chest", "Puffer", p, new Vector3(shoulderW * 0.95f, 0.13f * u, shoulderW * 0.72f), red);
                    }
                    Add(PrimitiveType.Cube, "Chest", "Zip", Vector3.Lerp(hips.position, chestP, 0.68f) + Fw * shoulderW * 0.36f, new Vector3(0.02f, 0.3f, 0.02f) * u, chrome);
                    // gold chain + medallion
                    for (int k = 0; k < 10; k++)
                    {
                        float a = Mathf.Lerp(-70f, 70f, k / 9f) * Mathf.Deg2Rad;
                        Vector3 p = neckP - up * (0.02f + 0.1f * Mathf.Cos(a * 0.9f) * 0) * u + Rt * Mathf.Sin(a) * hr * 0.75f + Fw * Mathf.Cos(a) * hr * 0.7f - up * Mathf.Cos(a) * 0.09f * u;
                        Add(PrimitiveType.Sphere, "Chest", "Chain", p, Vector3.one * 0.035f * u, gold);
                    }
                    Add(PrimitiveType.Cylinder, "Chest", "Medallion", neckP + Fw * hr * 0.75f - up * 0.16f * u, new Vector3(0.1f, 0.012f, 0.1f) * u, gold, Quaternion.AngleAxis(90f, Rt) * holder.rotation);
                    // big gloves
                    foreach (var h in new[] { "Hand_L", "Hand_R" })
                        if (B(h)) { Add(PrimitiveType.Sphere, h, "Glove", B(h).position, Vector3.one * 0.15f * u, red); Add(PrimitiveType.Cylinder, h, "Cuff", B(h).position + up * 0.07f * u, new Vector3(0.12f, 0.03f, 0.12f) * u, white); }
                    // chunky platform soles
                    foreach (var f in new[] { "Foot_L", "Foot_R" })
                    {
                        var ft = B(f); if (!ft) continue;
                        Add(PrimitiveType.Cube, f, "Platform", new Vector3(ft.position.x, bb.min.y + 0.02f * u, ft.position.z) + Fw * 0.04f * u, new Vector3(0.16f, 0.06f, 0.3f) * u, white);
                    }
                    break;
                }
                case Ability.Flash:
                {
                    var cyan = Mat.Get(Mat.Hex("#1FD6B4"), 0.8f, Mat.Hex("#1FD6B4") * 0.6f);
                    var yellow = Mat.Get(Mat.Hex("#FFE14A"), 0.6f, Mat.Hex("#FFE14A") * 0.8f);
                    var pink = Mat.Get(Mat.Hex("#FF4FD8"), 0.6f, Mat.Hex("#FF4FD8") * 0.9f);
                    var shell = Mat.Get(Mat.Hex("#EAF6FF"), 0.95f);
                    // big headphones with a glowing ring and an antenna star
                    Add(PrimitiveType.Capsule, "Head", "Headband", hc + up * hr * 0.95f, new Vector3(0.04f * u, hr * 1.05f, 0.05f * u), shell, Quaternion.AngleAxis(90f, Fw) * holder.rotation);
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        Vector3 p = hc + Rt * sd * hr * 1.02f;
                        var rot = Quaternion.AngleAxis(90f, Fw) * holder.rotation;
                        Add(PrimitiveType.Cylinder, "Head", "Cup", p, new Vector3(hr * 0.75f, 0.05f * u, hr * 0.75f), shell, rot);
                        Add(PrimitiveType.Cylinder, "Head", "CupGlow", p + Rt * sd * 0.05f * u, new Vector3(hr * 0.55f, 0.01f * u, hr * 0.55f), sd < 0 ? cyan : pink, rot);
                    }
                    Vector3 ant = hc + Rt * hr * 1.1f + up * hr * 0.2f;
                    Add(PrimitiveType.Cylinder, "Head", "Antenna", ant + up * 0.14f * u, new Vector3(0.015f, 0.14f, 0.015f) * u, chrome);
                    Add(PrimitiveType.Sphere, "Head", "AntennaStar", ant + up * 0.3f * u, Vector3.one * 0.07f * u, yellow);
                    // glow-stick bracelets
                    foreach (var h in new[] { "Hand_L", "Hand_R" })
                        if (B(h))
                            for (int k = 0; k < 2; k++)
                                Add(PrimitiveType.Cylinder, h, "GlowStick", B(h).position + up * (0.03f + k * 0.035f) * u, new Vector3(0.1f, 0.01f, 0.1f) * u, k == 0 ? cyan : pink);
                    // flip phone on the hip
                    Vector3 hp = hips.position + Rt * shoulderW * 0.45f + Fw * 0.03f * u;
                    Add(PrimitiveType.Cube, "Hips", "Phone", hp, new Vector3(0.05f, 0.1f, 0.025f) * u, Mat.Get(Mat.Hex("#FF4FD8"), 0.9f));
                    Add(PrimitiveType.Cube, "Hips", "PhoneScreen", hp + Fw * 0.014f * u + up * 0.02f * u, new Vector3(0.035f, 0.04f, 0.005f) * u, cyan);
                    // star sticker on the back of the shirt
                    Add(PrimitiveType.Sphere, "Chest", "BackStar", chestP - Fw * shoulderW * 0.36f, new Vector3(0.12f, 0.12f, 0.02f) * u, yellow);
                    break;
                }
            }
            holder.localScale = Vector3.Scale(holder.localScale, Looks[def.Ability].Proportions);
        }
    }
}
