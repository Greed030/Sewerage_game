using System.Collections;
using UnityEngine;

namespace Sewer
{
    /// <summary>Sewer goblin: fast, chases you, winds up a club swing. Built from simple cartoon shapes.</summary>
    public class Goblin : Enemy
    {
        float ringR, angle, dir = 1, nextSwing;
        bool swinging;
        Transform legL, legR, armL, armR, head;
        protected override bool Busy => swinging;
        static readonly string[] Skins = { "#6FB33A", "#4E9E6B", "#8BAA2E", "#5D8F8A" };

        public static Goblin Spawn(Vector3 pos, float ringRadius, float angle, Transform parent)
        {
            var g = new GameObject("Goblin");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var cc = g.AddComponent<CharacterController>();
            cc.height = 1.35f; cc.radius = 0.38f; cc.center = new Vector3(0, 0.68f, 0); cc.stepOffset = 0.5f;
            var hp = g.AddComponent<Health>(); hp.ResetHealth(45);
            var gb = g.AddComponent<Goblin>();
            gb.ringR = ringRadius; gb.angle = angle; gb.dir = Random.value > 0.5f ? 1 : -1;
            gb.BuildVisual();
            Geo.SetLayer(g, Geo.CamIgnoreLayer);
            hp.Died += () => gb.StartCoroutine(gb.Death());
            return gb;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = pos; return t;
        }

        void BuildVisual()
        {
            Color skinC = Mat.Hex(Skins[Random.Range(0, Skins.Length)]);
            var skin = Mat.Get(skinC, 0.35f);
            var skinDark = Mat.Get(skinC * 0.7f, 0.3f);
            var cloth = Mat.Get(Mat.Hex(Random.value < 0.5f ? "#7A4A2A" : "#5B3F7A"), 0.2f);
            var eye = Mat.Get(Mat.Hex("#FFF36B"), 0.8f, Mat.Hex("#B8A000"));
            var black = Mat.Get(Mat.Hex("#140C10"), 0.3f);
            var tooth = Mat.Get(Mat.Hex("#F4EED8"), 0.5f);
            var wood = Mat.Get(Mat.Hex("#7B5530"), 0.2f);
            var metal = Mat.Get(Mat.Hex("#8E8A96"), 0.7f);
            visual = new GameObject("Visual").transform; visual.SetParent(transform, false);
            // body + belly + loincloth
            Geo.Prim(PrimitiveType.Sphere, visual, "Body", new Vector3(0, 0.62f, 0), new Vector3(0.62f, 0.62f, 0.5f), skin);
            Geo.Prim(PrimitiveType.Sphere, visual, "Belly", new Vector3(0, 0.56f, 0.12f), new Vector3(0.45f, 0.4f, 0.32f), Mat.Get(Color.Lerp(skinC, Color.white, 0.3f), 0.3f));
            Geo.Prim(PrimitiveType.Cylinder, visual, "Loincloth", new Vector3(0, 0.4f, 0), new Vector3(0.62f, 0.09f, 0.52f), cloth);
            // head: big, with long ears, nose, eyes, teeth
            head = Pivot(visual, "Head", new Vector3(0, 1.05f, 0.05f));
            Geo.Prim(PrimitiveType.Sphere, head, "Skull", Vector3.zero, new Vector3(0.58f, 0.5f, 0.52f), skin);
            for (int s = -1; s <= 1; s += 2)
            {
                var ear = Geo.Prim(PrimitiveType.Sphere, head, "Ear", new Vector3(0.36f * s, 0.06f, -0.02f), new Vector3(0.5f, 0.12f, 0.2f), skinDark);
                ear.transform.localRotation = Quaternion.Euler(0, 0, 18f * s);
                Geo.Prim(PrimitiveType.Sphere, head, "Eye", new Vector3(0.12f * s, 0.07f, 0.22f), new Vector3(0.14f, 0.15f, 0.08f), eye);
                Geo.Prim(PrimitiveType.Sphere, head, "Pupil", new Vector3(0.12f * s, 0.07f, 0.26f), new Vector3(0.05f, 0.08f, 0.03f), black);
                Geo.Prim(PrimitiveType.Cube, head, "Tooth", new Vector3(0.07f * s, -0.15f, 0.22f), new Vector3(0.05f, 0.08f, 0.03f), tooth);
            }
            var nose = Geo.Prim(PrimitiveType.Capsule, head, "Nose", new Vector3(0, -0.02f, 0.3f), new Vector3(0.1f, 0.12f, 0.1f), skinDark);
            nose.transform.localRotation = Quaternion.Euler(70, 0, 0);
            Geo.Prim(PrimitiveType.Cube, head, "Mouth", new Vector3(0, -0.12f, 0.23f), new Vector3(0.22f, 0.04f, 0.03f), black);
            var helmet = Geo.Prim(PrimitiveType.Sphere, head, "Helmet", new Vector3(0, 0.17f, -0.02f), new Vector3(0.6f, 0.3f, 0.55f), metal);
            // arms and legs on pivots (animated)
            armL = Pivot(visual, "ArmL", new Vector3(-0.32f, 0.82f, 0)); armR = Pivot(visual, "ArmR", new Vector3(0.32f, 0.82f, 0));
            Geo.Prim(PrimitiveType.Capsule, armL, "Arm", new Vector3(0, -0.2f, 0), new Vector3(0.14f, 0.22f, 0.14f), skin);
            Geo.Prim(PrimitiveType.Capsule, armR, "Arm", new Vector3(0, -0.2f, 0), new Vector3(0.14f, 0.22f, 0.14f), skin);
            Geo.Prim(PrimitiveType.Sphere, armL, "Hand", new Vector3(0, -0.42f, 0), Vector3.one * 0.15f, skinDark);
            Geo.Prim(PrimitiveType.Sphere, armR, "Hand", new Vector3(0, -0.42f, 0), Vector3.one * 0.15f, skinDark);
            // spiked club in the right hand
            var club = Pivot(armR, "Club", new Vector3(0, -0.42f, 0.05f));
            Geo.Prim(PrimitiveType.Cylinder, club, "Handle", new Vector3(0, 0, 0.3f), new Vector3(0.07f, 0.3f, 0.07f), wood).transform.localRotation = Quaternion.Euler(90, 0, 0);
            Geo.Prim(PrimitiveType.Sphere, club, "Knob", new Vector3(0, 0, 0.65f), new Vector3(0.22f, 0.22f, 0.3f), wood);
            for (int k = 0; k < 4; k++)
                Geo.Prim(PrimitiveType.Cube, club, "Spike", Quaternion.Euler(0, 0, k * 90f) * new Vector3(0.12f, 0, 0) + new Vector3(0, 0, 0.68f), Vector3.one * 0.06f, metal);
            legL = Pivot(visual, "LegL", new Vector3(-0.15f, 0.38f, 0)); legR = Pivot(visual, "LegR", new Vector3(0.15f, 0.38f, 0));
            Geo.Prim(PrimitiveType.Capsule, legL, "Leg", new Vector3(0, -0.17f, 0), new Vector3(0.16f, 0.18f, 0.16f), skinDark);
            Geo.Prim(PrimitiveType.Capsule, legR, "Leg", new Vector3(0, -0.17f, 0), new Vector3(0.16f, 0.18f, 0.16f), skinDark);
            Geo.Prim(PrimitiveType.Sphere, legL, "Foot", new Vector3(0, -0.34f, 0.08f), new Vector3(0.18f, 0.1f, 0.3f), skinDark);
            Geo.Prim(PrimitiveType.Sphere, legR, "Foot", new Vector3(0, -0.34f, 0.08f), new Vector3(0.18f, 0.1f, 0.3f), skinDark);
            visual.localScale = Vector3.one * 1.15f;
        }

        void Update()
        {
            if (Hp.Dead) return;
            Vector3 horiz = Vector3.zero;
            var t = Target;
            if (swinging || hopping) { Step(Vector3.zero); Animate(0); return; }
            if (HandleWater(t ? t.transform.position : Vector3.zero, ref horiz, 6f)) { Step(horiz); Animate(horiz.magnitude); return; }
            if (!Stunned && !Staggered)
            {
                if (t && Mathf.Abs(t.transform.position.y - transform.position.y) < 2.5f &&
                    (t.transform.position - transform.position).sqrMagnitude < 15f * 15f)
                {
                    Vector3 to = t.transform.position - transform.position; to.y = 0;
                    horiz = to.normalized * 6.2f * HurtLimp;
                    if (to.sqrMagnitude < 2.1f * 2.1f && Time.time > nextSwing) { StartCoroutine(Swing(t)); horiz = Vector3.zero; }
                }
                else
                {
                    angle += dir * (2.4f / ringR) * Mathf.Rad2Deg * Time.deltaTime;
                    Vector3 goal = Geo.Polar(angle, ringR, transform.position.y);
                    Vector3 to = goal - transform.position; to.y = 0;
                    horiz = to.sqrMagnitude > 0.01f ? to.normalized * 2.4f : Vector3.zero;
                    if (Random.value < 0.002f) dir = -dir;
                }
            }
            Step(horiz);
            Animate(horiz.magnitude);
        }

        void Animate(float speed)
        {
            float run = Mathf.Clamp01(speed / 6f), ph = Time.time * (6f + 8f * run);
            float sw = Mathf.Sin(ph) * 45f * run;
            if (legL) legL.localRotation = Quaternion.Euler(sw, 0, 0);
            if (legR) legR.localRotation = Quaternion.Euler(-sw, 0, 0);
            if (!swinging)
            {
                if (armL) armL.localRotation = Quaternion.Euler(-sw * 0.8f, 0, -10f);
                if (armR) armR.localRotation = Quaternion.Euler(sw * 0.5f - 20f, 0, 10f);
            }
            if (head) head.localRotation = Quaternion.Euler(Mathf.Sin(ph * 2f) * 4f * run, 0, Mathf.Sin(ph) * 5f * run);
            if (visual && !Busy && !Staggered) visual.localPosition = Vector3.up * Mathf.Abs(Mathf.Sin(ph)) * 0.08f * run;
        }

        /// <summary>Club raised high (wind-up), then a fast overhead smash.</summary>
        IEnumerator Swing(Player t)
        {
            swinging = true;
            nextSwing = Time.time + 1.4f;
            Vector3 dirTo = t.transform.position - transform.position; dirTo.y = 0;
            if (dirTo.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(dirTo.normalized);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.38f)
            {
                if (Hp.Dead || Stunned) { swinging = false; yield break; }
                armR.localRotation = Quaternion.Euler(Mathf.Lerp(-20f, -170f, k), 0, 15f);
                armL.localRotation = Quaternion.Euler(-60f * k, 0, -25f * k);
                visual.localRotation = Quaternion.Euler(-12f * k, 0, 0);
                yield return null;
            }
            bool hit = false;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.12f)
            {
                armR.localRotation = Quaternion.Euler(Mathf.Lerp(-170f, 40f, k), 0, 10f);
                visual.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, 14f, k), 0, 0);
                if (!hit && k > 0.6f && t && !t.Hp.Dead)
                {
                    Vector3 d = t.transform.position - transform.position;
                    if (Mathf.Abs(d.y) < 1.6f && new Vector3(d.x, 0, d.z).magnitude < 2.2f)
                    {
                        hit = true;
                        t.Hp.Hit(12);
                        t.Knock(transform.forward * 7f);
                        Fx.Pop(t.transform.position + Vector3.up * 1.7f, "hit_bonk", 1f);
                    }
                }
                yield return null;
            }
            Fx.Burst(transform.position + transform.forward * 1.4f + Vector3.up * 0.1f, new Color(0.6f, 0.55f, 0.5f, 0.8f), 8, 2.5f, 0.4f, 0.4f, 0.1f, "fx_soft");
            yield return new WaitForSeconds(0.3f);
            visual.localRotation = Quaternion.identity;
            swinging = false;
        }

        IEnumerator Death()
        {
            enabled = false; cc.enabled = false;
            Fx.Pop(transform.position + Vector3.up * 1.6f, "hit_bonk", 1.3f);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.5f)
            {
                if (!visual) break;
                visual.localRotation = Quaternion.Euler(-90f * Mathf.SmoothStep(0, 1, t), 720f * t, 0);
                visual.localPosition = Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.2f;
                yield return null;
            }
            Fx.Burst(transform.position + Vector3.up * 0.6f, Color.white, 18, 5f, 0.5f, 0.5f, 0f, "fx_soft", false, new Color(0.6f, 1f, 0.5f));
            Fx.Burst(transform.position + Vector3.up * 0.6f, Mat.Hex("#FFE45C"), 8, 4f, 0.25f, 0.4f, 0f, "fx_star", true);
            Destroy(gameObject);
        }
    }

    /// <summary>Spitter plant: rooted to the floor, turns its head to you and spits goo balls in an arc.</summary>
    public class SpitPlant : Enemy
    {
        float nextSpit;
        bool spitting;
        Transform stem, head, jaw;
        Color goo;
        protected override bool Busy => spitting;
        protected override float KnockScale => 0f;
        protected override float StaggerTime => 0.5f;
        static readonly string[] Heads = { "#C93C8A", "#7B3FC9", "#E0782A" };

        public static SpitPlant Spawn(Vector3 pos, Transform parent)
        {
            var g = new GameObject("SpitPlant");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var cc = g.AddComponent<CharacterController>();
            cc.height = 1.9f; cc.radius = 0.45f; cc.center = new Vector3(0, 0.95f, 0);
            var hp = g.AddComponent<Health>(); hp.ResetHealth(40);
            var p = g.AddComponent<SpitPlant>();
            p.BuildVisual();
            p.nextSpit = Time.time + Random.Range(1f, 3f);
            Geo.SetLayer(g, Geo.CamIgnoreLayer);
            hp.Died += () => p.StartCoroutine(p.Death());
            return p;
        }

        void BuildVisual()
        {
            var leaf = Mat.Get(Mat.Hex("#3FA34D"), 0.35f);
            var leafDark = Mat.Get(Mat.Hex("#2A7337"), 0.3f);
            var headCol = Mat.Hex(Heads[Random.Range(0, Heads.Length)]);
            var headM = Mat.Get(headCol, 0.45f);
            var spots = Mat.Get(Color.Lerp(headCol, Color.white, 0.6f), 0.4f);
            var mouth = Mat.Get(Mat.Hex("#2A0A1A"), 0.2f);
            var tooth = Mat.Get(Mat.Hex("#F4EED8"), 0.5f);
            goo = Mat.Hex("#9CFF3A");
            visual = new GameObject("Visual").transform; visual.SetParent(transform, false);
            // leaves around the roots + a crack in the floor
            for (int k = 0; k < 6; k++)
            {
                var lf = Geo.Prim(PrimitiveType.Sphere, visual, "Leaf", Quaternion.Euler(0, k * 60f, 0) * new Vector3(0, 0.08f, 0.45f), new Vector3(0.35f, 0.06f, 0.75f), k % 2 == 0 ? leaf : leafDark);
                lf.transform.localRotation = Quaternion.Euler(-12f, k * 60f, 0);
            }
            Geo.Prim(PrimitiveType.Sphere, visual, "Bulb", new Vector3(0, 0.15f, 0), new Vector3(0.55f, 0.35f, 0.55f), leafDark);
            // stem (bends toward the player)
            stem = new GameObject("Stem").transform; stem.SetParent(visual, false); stem.localPosition = new Vector3(0, 0.25f, 0);
            Geo.Prim(PrimitiveType.Capsule, stem, "StemA", new Vector3(0, 0.45f, 0), new Vector3(0.18f, 0.45f, 0.18f), leaf);
            var sl = Geo.Prim(PrimitiveType.Sphere, stem, "StemLeaf", new Vector3(0.18f, 0.55f, 0), new Vector3(0.45f, 0.05f, 0.2f), leaf);
            sl.transform.localRotation = Quaternion.Euler(0, 0, 25f);
            // head: spotted bulb with a toothy mouth (jaw opens to spit)
            head = new GameObject("Head").transform; head.SetParent(stem, false); head.localPosition = new Vector3(0, 1.05f, 0);
            Geo.Prim(PrimitiveType.Sphere, head, "Top", new Vector3(0, 0.12f, 0), new Vector3(0.75f, 0.55f, 0.75f), headM);
            for (int k = 0; k < 5; k++)
                Geo.Prim(PrimitiveType.Sphere, head, "Spot", Quaternion.Euler(-30f - k * 8f, k * 72f, 0) * new Vector3(0, 0, 0.36f) + new Vector3(0, 0.15f, 0), Vector3.one * 0.12f, spots);
            Geo.Prim(PrimitiveType.Sphere, head, "MouthHole", new Vector3(0, 0.0f, 0.24f), new Vector3(0.42f, 0.22f, 0.3f), mouth);
            for (int k = -2; k <= 2; k++) Geo.Prim(PrimitiveType.Cube, head, "ToothTop", new Vector3(k * 0.07f, 0.05f, 0.36f), new Vector3(0.04f, 0.07f, 0.03f), tooth);
            jaw = new GameObject("Jaw").transform; jaw.SetParent(head, false); jaw.localPosition = new Vector3(0, -0.05f, 0.05f);
            Geo.Prim(PrimitiveType.Sphere, jaw, "Chin", new Vector3(0, -0.07f, 0.12f), new Vector3(0.6f, 0.25f, 0.5f), headM);
            for (int k = -2; k <= 2; k++) Geo.Prim(PrimitiveType.Cube, jaw, "ToothBot", new Vector3(k * 0.07f, 0.04f, 0.33f), new Vector3(0.04f, 0.06f, 0.03f), tooth);
            visual.localScale = Vector3.one * 1.1f;
        }

        void Update()
        {
            if (Hp.Dead) return;
            var t = Target;
            float sway = Mathf.Sin(Time.time * 1.6f + transform.position.x) * 6f;
            if (t && !spitting)
            {
                Vector3 to = t.transform.position - transform.position;
                bool near = Mathf.Abs(to.y) < 3f && to.sqrMagnitude < 17f * 17f;
                if (near)
                {
                    Vector3 flat = new Vector3(to.x, 0, to.z);
                    if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat.normalized), 4f * Time.deltaTime);
                    if (stem) stem.localRotation = Quaternion.Euler(12f, 0, sway * 0.5f);
                    if (Time.time > nextSpit && !Stunned && !Staggered) StartCoroutine(Spit(t));
                }
                else if (stem) stem.localRotation = Quaternion.Euler(0, 0, sway);
            }
            if (jaw && !spitting) jaw.localRotation = Quaternion.Euler(Mathf.Abs(Mathf.Sin(Time.time * 3f)) * 10f, 0, 0);
        }

        /// <summary>Rears back, cheeks swell, the jaw snaps open and a goo ball flies at you.</summary>
        IEnumerator Spit(Player t)
        {
            spitting = true;
            nextSpit = Time.time + Random.Range(2.2f, 3.2f);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.5f)
            {
                if (Hp.Dead || Stunned) { spitting = false; yield break; }
                stem.localRotation = Quaternion.Euler(Mathf.Lerp(12f, -28f, k), 0, 0);
                head.localScale = Vector3.one * (1 + 0.25f * k);
                jaw.localRotation = Quaternion.Euler(5f * k, 0, 0);
                yield return null;
            }
            stem.localRotation = Quaternion.Euler(30f, 0, 0);
            jaw.localRotation = Quaternion.Euler(45f, 0, 0);
            head.localScale = Vector3.one * 0.9f;
            Vector3 mouth = head.position + transform.forward * 0.5f;
            Vector3 target = t ? t.transform.position + Random.insideUnitSphere * 0.6f : mouth + transform.forward * 6f;
            target.y = t ? t.transform.position.y : transform.position.y;
            GooShot.Launch(mouth, target, goo, 9f, 0.7f, 0.4f);
            Fx.Burst(mouth, goo, 8, 3f, 0.2f, 0.35f, 1f, "fx_blob", false);
            yield return new WaitForSeconds(0.25f);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.3f)
            {
                stem.localRotation = Quaternion.Euler(Mathf.Lerp(30f, 12f, k), 0, 0);
                jaw.localRotation = Quaternion.Euler(Mathf.Lerp(45f, 0, k), 0, 0);
                head.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, k);
                yield return null;
            }
            spitting = false;
        }

        IEnumerator Death()
        {
            enabled = false; cc.enabled = false;
            Fx.Pop(transform.position + Vector3.up * 2f, "hit_splat", 1.2f);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.6f)
            {
                if (!visual) break;
                if (stem) stem.localRotation = Quaternion.Euler(Mathf.Lerp(0, 95f, t), 0, Mathf.Sin(t * 30f) * 10f * (1 - t));
                if (head) head.localScale = Vector3.one * (1 - 0.5f * t);
                yield return null;
            }
            Fx.Burst(transform.position + Vector3.up * 0.6f, goo, 18, 5f, 0.3f, 0.6f, 1.5f, "fx_blob", false, Mat.Hex("#3FA34D"));
            Fx.Splat(transform.position, 1.8f, "slime_b");
            Destroy(gameObject);
        }
    }
}
