using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sewer
{
    /// <summary>Common base: health, knockback, stun, gravity-driven CharacterController movement.</summary>
    [RequireComponent(typeof(CharacterController))]
    public abstract class Enemy : MonoBehaviour
    {
        public static readonly List<Enemy> All = new();

        public Health Hp;
        protected CharacterController cc;
        protected Transform visual;
        protected Vector3 knock;
        protected float yVel, stunUntil;
        public bool Stunned => Time.time < stunUntil;

        protected virtual void Awake()
        {
            cc = GetComponent<CharacterController>();
            Hp = GetComponent<Health>();
            All.Add(this);
            if (Hp) Hp.Damaged += _ => { if (!Hp.Dead && visual) { StartCoroutine(Squash()); StartCoroutine(Flinch()); } };
        }

        protected float staggerUntil;
        protected virtual float FlinchAngle => 32f;
        protected virtual float StaggerTime => 0.32f;
        int flinches;
        /// <summary>Hurt reaction: recoil away from the player, wobble, brief stagger (and a limp when badly hurt).</summary>
        IEnumerator Flinch()
        {
            int id = ++flinches;
            staggerUntil = Time.time + StaggerTime;
            var p = SewerGame.Instance ? SewerGame.Instance.Player : null;
            Vector3 away = p ? transform.position - p.transform.position : -transform.forward; away.y = 0;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            Vector3 axisW = Vector3.Cross(Vector3.up, away.normalized);       // tip back, away from the hit
            for (float t = 0; t < 1; t += Time.deltaTime / 0.38f)
            {
                if (id != flinches || !visual || Hp.Dead || Busy) yield break;
                float k = Mathf.Sin(t * Mathf.PI) * (1 - 0.4f * t);
                float wob = Mathf.Sin(t * 30f) * 7f * (1 - t);
                Vector3 axisL = transform.InverseTransformDirection(axisW);
                visual.localRotation = Quaternion.AngleAxis(FlinchAngle * k, axisL) * Quaternion.Euler(0, wob, 0);
                yield return null;
            }
            if (id == flinches && visual && !Hp.Dead && !Busy) visual.localRotation = Quaternion.identity;
        }
        /// <summary>True while an attack / death animation owns the visual.</summary>
        protected virtual bool Busy => false;
        protected bool Staggered => Time.time < staggerUntil;
        protected float HurtLimp => Hp && Hp.Current < Hp.Max * 0.35f ? 0.6f : 1f;

        // ---- toxic water: wade to a bank and hop out
        protected bool hopping;
        protected bool HandleWater(Vector3 preferTo, ref Vector3 horiz, float speed)
        {
            if (hopping) { horiz = Vector3.zero; return true; }
            if (!LevelBuilder.InWater(transform.position, out _)) return false;
            Vector3 flat = new Vector3(transform.position.x, 0, transform.position.z);
            float r = flat.magnitude;
            int ri = -1;
            for (int k = 0; k < LevelBuilder.Rings.Length; k++) if (Mathf.Abs(r - LevelBuilder.Rings[k].R) < LevelBuilder.ChannelHalf + 0.5f) ri = k;
            if (ri < 0) return false;
            var ring = LevelBuilder.Rings[ri];
            float du = r - ring.R;
            float want = preferTo.sqrMagnitude > 0.01f ? new Vector3(preferTo.x, 0, preferTo.z).magnitude - ring.R : du;
            float sideSign = Mathf.Abs(want) > LevelBuilder.ChannelHalf ? Mathf.Sign(want) : Mathf.Sign(du == 0 ? 1 : du);
            Vector3 bank = flat.normalized * sideSign;
            horiz = bank * speed * 0.6f;
            if (Mathf.Abs(du) > LevelBuilder.ChannelHalf - cc.radius - 0.3f && Mathf.Sign(du) == sideSign)
                StartCoroutine(Hop(ring, sideSign, flat.normalized));
            return true;
        }

        IEnumerator Hop(LevelBuilder.RingDef ring, float side, Vector3 radial)
        {
            hopping = true; cc.enabled = false;
            Vector3 a = transform.position;
            Vector3 b = radial * (ring.R + side * (LevelBuilder.ChannelHalf + 1.0f));
            b.y = ring.Y + 0.05f;
            transform.rotation = Quaternion.LookRotation(radial * side);
            Fx.Burst(a + Vector3.up * 0.2f, new Color(0.55f, 1f, 0.3f, 0.9f), 14, 3f, 0.18f, 0.6f, 1f, "fx_soft", false);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.5f)
            {
                float e = Mathf.SmoothStep(0, 1, t);
                transform.position = Vector3.Lerp(a, b, e) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.2f;
                yield return null;
            }
            transform.position = b;
            cc.enabled = true; yVel = 0; hopping = false;
        }

        Vector3 visualBase; bool baseSet; int squashes;
        protected Vector3 VisualBase { get { if (!baseSet && visual) { visualBase = visual.localScale; baseSet = true; } return visualBase; } }

        /// <summary>Cartoon squash & stretch when hit.</summary>
        IEnumerator Squash()
        {
            var b = VisualBase; int id = ++squashes;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.22f)
            {
                if (id != squashes || !visual || Hp.Dead) yield break;
                float k = Mathf.Sin(t * Mathf.PI) * (1 - t);
                visual.localScale = Vector3.Scale(b, new Vector3(1 + 0.35f * k, 1 - 0.3f * k, 1 + 0.35f * k));
                yield return null;
            }
            if (visual) visual.localScale = b;
        }

        protected virtual void OnDestroy() => All.Remove(this);

        public void Knock(Vector3 v)
        {
            knock += v * KnockScale;
            if (KnockScale >= 1f && cc && cc.isGrounded) yVel = Mathf.Max(yVel, 3.2f);   // small pop into the air
        }
        protected virtual float KnockScale => 2.2f;
        public void Stun(float t)
        {
            stunUntil = Mathf.Max(stunUntil, Time.time + t);
            StartCoroutine(Fx.StunStars(transform, t, cc.height + 0.3f));
        }

        protected Player Target
        {
            get
            {
                var p = SewerGame.Instance.Player;
                return p && !p.Hp.Dead && !p.Invisible && SewerGame.Instance.Playing ? p : null;
            }
        }

        protected void Step(Vector3 horiz)
        {
            if (hopping || !cc.enabled) return;
            if (cc.isGrounded && yVel < 0) yVel = -2f;
            yVel -= 20f * Time.deltaTime;
            knock = Vector3.MoveTowards(knock, Vector3.zero, 20f * Time.deltaTime);
            cc.Move((horiz + knock + Vector3.up * yVel) * Time.deltaTime);
            if (horiz.sqrMagnitude > 0.05f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(horiz.normalized), 8f * Time.deltaTime);
        }

        protected IEnumerator DieRoutine(float shrink = 0.4f)
        {
            enabled = false;
            cc.enabled = false;
            Vector3 s0 = transform.localScale;
            for (float t = 0; t < 1; t += Time.deltaTime / shrink)
            {
                transform.localScale = Vector3.Lerp(s0, new Vector3(s0.x * 1.4f, 0.05f, s0.z * 1.4f), t);
                yield return null;
            }
            Destroy(gameObject);
        }
    }

    /// <summary>Sewer crawler: patrols the ring, chases you when close. Can be avoided.</summary>
    public class Crawler : Enemy
    {
        float ringR, angle, dir = 1, nextBite;
        bool biting;
        protected override bool Busy => biting;
        Transform legsA, legsB, bodyT;
        Quaternion legsA0 = Quaternion.identity, legsB0 = Quaternion.identity;
        Vector3 body0;
        static readonly string[] Variants = { "Crawler_Toxic", "Crawler_Grape", "Crawler_Rust" };

        public static Crawler Spawn(Vector3 pos, float ringRadius, float angle, Transform parent)
        {
            var g = new GameObject("Crawler");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var cc = g.AddComponent<CharacterController>();
            cc.height = 0.9f; cc.radius = 0.45f; cc.center = new Vector3(0, 0.45f, 0); cc.stepOffset = 0.55f;
            var hp = g.AddComponent<Health>(); hp.ResetHealth(35);
            var c = g.AddComponent<Crawler>();
            c.ringR = ringRadius; c.angle = angle; c.dir = Random.value > 0.5f ? 1 : -1;
            c.BuildVisual();
            Geo.SetLayer(g, Geo.CamIgnoreLayer);
            hp.Died += () => c.StartCoroutine(c.Death());
            return c;
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = FindDeep(c, n); if (r) return r; }
            return null;
        }

        void BuildVisual()
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var model = PropLib.SpawnMob(Variants[Random.Range(0, Variants.Length)], visual);
            if (model)
            {
                visual.localScale = Vector3.one * 0.95f;
                legsA = FindDeep(model.transform, "LegsA"); legsB = FindDeep(model.transform, "LegsB"); bodyT = FindDeep(model.transform, "Body");
                if (legsA) legsA0 = legsA.localRotation;
                if (legsB) legsB0 = legsB.localRotation;
                if (bodyT) body0 = bodyT.localPosition;
                return;
            }
            Object.Destroy(visual.gameObject);
            var body = Mat.Get(Mat.Hex("#5B6B3A"), 0.4f);
            var dark = Mat.Get(Mat.Hex("#2C331C"), 0.3f);
            var eye = Mat.Get(Mat.Hex("#FFF36B"), 0.8f, Mat.Hex("#C8B800"));
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            Geo.Prim(PrimitiveType.Sphere, visual, "Body", new Vector3(0, 0.45f, 0), new Vector3(1.0f, 0.6f, 1.25f), body);
            Geo.Prim(PrimitiveType.Sphere, visual, "Hump", new Vector3(0, 0.75f, -0.15f), new Vector3(0.6f, 0.35f, 0.6f), dark);
            Geo.Prim(PrimitiveType.Sphere, visual, "EyeL", new Vector3(-0.2f, 0.6f, 0.55f), Vector3.one * 0.2f, eye);
            Geo.Prim(PrimitiveType.Sphere, visual, "EyeR", new Vector3(0.2f, 0.6f, 0.55f), Vector3.one * 0.2f, eye);
            legsA = new GameObject("LegsA").transform; legsA.SetParent(visual, false);
            legsB = new GameObject("LegsB").transform; legsB.SetParent(visual, false);
            for (int i = 0; i < 3; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    var parent = (i + (s > 0 ? 1 : 0)) % 2 == 0 ? legsA : legsB;
                    var leg = Geo.Prim(PrimitiveType.Cube, parent, "Leg", new Vector3(0.55f * s, 0.25f, -0.35f + i * 0.35f), new Vector3(0.45f, 0.08f, 0.1f), dark);
                    leg.transform.localRotation = Quaternion.Euler(0, 0, -30f * s);
                }
        }


        /// <summary>Bite: rear up and pull back (wind-up, dodgeable), pounce with a chomp, recover.</summary>
        IEnumerator Pounce(Player t)
        {
            biting = true;
            nextBite = Time.time + 1.3f;
            Vector3 dirTo = t.transform.position - transform.position; dirTo.y = 0;
            dirTo = dirTo.sqrMagnitude > 1e-4f ? dirTo.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(dirTo);
            // wind-up: rear up, legs twitch
            for (float k = 0; k < 1; k += Time.deltaTime / 0.32f)
            {
                if (!visual || Hp.Dead || Stunned) { biting = false; if (visual) { visual.localRotation = Quaternion.identity; visual.localPosition = Vector3.zero; } yield break; }
                visual.localRotation = Quaternion.Euler(-28f * Mathf.SmoothStep(0, 1, k), 0, Mathf.Sin(k * 40f) * 3f);
                visual.localPosition = -Vector3.forward * 0.25f * k + Vector3.up * 0.1f * k;
                yield return null;
            }
            // pounce
            bool hit = false;
            Vector3 start = transform.position;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.16f)
            {
                if (!visual || Hp.Dead) break;
                visual.localRotation = Quaternion.Euler(Mathf.Lerp(-28f, 18f, k), 0, 0);
                visual.localPosition = Vector3.forward * Mathf.Lerp(-0.25f, 0.6f, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.45f;
                if (cc.enabled) cc.Move(dirTo * 7f * Time.deltaTime);
                if (!hit && t && !t.Hp.Dead && (t.transform.position - transform.position).sqrMagnitude < 1.7f * 1.7f && Mathf.Abs(t.transform.position.y - transform.position.y) < 1.6f)
                {
                    hit = true;
                    t.Hp.Hit(10);
                    t.Knock(dirTo * 6f);
                    Fx.Pop(t.transform.position + Vector3.up * 1.6f, "hit_bam", 0.9f);
                    Fx.Burst(t.transform.position + Vector3.up * 1.0f, Color.white, 6, 3.5f, 0.25f, 0.3f, 0f, "fx_star", true);
                }
                yield return null;
            }
            // recover
            for (float k = 0; k < 1; k += Time.deltaTime / 0.3f)
            {
                if (!visual || Hp.Dead) break;
                visual.localRotation = Quaternion.Slerp(Quaternion.Euler(18f, 0, 0), Quaternion.identity, k);
                visual.localPosition = Vector3.Lerp(Vector3.forward * 0.6f, Vector3.zero, k);
                yield return null;
            }
            if (visual) { visual.localRotation = Quaternion.identity; visual.localPosition = Vector3.zero; }
            biting = false;
        }

        Color GooColor()
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials)
                    if (m && m.name.StartsWith("Skin") && m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            return Mat.Hex("#7CFF3A");
        }

        /// <summary>Flip on its back, legs twitch, then pop into goo.</summary>
        IEnumerator Death()
        {
            enabled = false; cc.enabled = false;
            Color goo = GooColor();
            Fx.Pop(transform.position + Vector3.up * 1.2f, "hit_bonk", 1.3f);
            var b = VisualBase;
            Vector3 p0 = transform.position;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.35f)
            {
                if (!visual) break;
                visual.localPosition = Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.8f + 0.45f * t);
                visual.localRotation = Quaternion.Euler(0, 0, 180f * Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            for (float t = 0; t < 0.7f; t += Time.deltaTime)
            {
                float w = Mathf.Sin(t * 60f) * 35f * (1 - t / 0.7f);
                if (legsA) legsA.localRotation = Quaternion.AngleAxis(w, Vector3.up) * legsA0;
                if (legsB) legsB.localRotation = Quaternion.AngleAxis(-w, Vector3.up) * legsB0;
                yield return null;
            }
            for (float t = 0; t < 1; t += Time.deltaTime / 0.14f)
            {
                if (visual) visual.localScale = Vector3.Scale(b, new Vector3(1 + 0.5f * t, 1 - 0.9f * t, 1 + 0.5f * t));
                yield return null;
            }
            Fx.Burst(p0 + Vector3.up * 0.5f, goo, 22, 6f, 0.35f, 0.8f, 1.6f, "fx_blob", false, Mat.Hex("#B6FF3C"), 0.4f);
            Fx.Burst(p0 + Vector3.up * 0.5f, Color.white, 8, 5f, 0.3f, 0.35f, 0f, "fx_star", true);
            Fx.Splat(p0, 2.2f, Random.value < 0.5f ? "slime_a" : "slime_b");
            Fx.Pop(p0 + Vector3.up * 1.0f, "hit_splat", 1.5f);
            Destroy(gameObject);
        }

        void Update()
        {
            if (Hp.Dead) return;
            Vector3 horiz = Vector3.zero;
            var t = Target;
            if (biting || hopping) { Step(Vector3.zero); return; }
            if (HandleWater(t ? t.transform.position : Vector3.zero, ref horiz, 5.2f)) { Step(horiz); return; }
            if (!Stunned && !Staggered)
            {
                if (t && Mathf.Abs(t.transform.position.y - transform.position.y) < 2.5f &&
                    (t.transform.position - transform.position).sqrMagnitude < 13f * 13f)
                {
                    Vector3 to = t.transform.position - transform.position; to.y = 0;
                    horiz = to.normalized * 5.2f * HurtLimp;
                    if (to.sqrMagnitude < 2.4f * 2.4f && Time.time > nextBite)
                    {
                        StartCoroutine(Pounce(t));
                        horiz = Vector3.zero;
                    }
                }
                else
                {
                    // patrol along the ring
                    angle += dir * (2.2f / ringR) * Mathf.Rad2Deg * Time.deltaTime;
                    Vector3 goal = Geo.Polar(angle, ringR, transform.position.y);
                    Vector3 to = goal - transform.position; to.y = 0;
                    horiz = to.sqrMagnitude > 0.01f ? to.normalized * 2.2f : Vector3.zero;
                    if (Random.value < 0.002f) dir = -dir;
                }
            }
            Step(horiz);
            float wig = Mathf.Sin(Time.time * 18f) * (horiz.sqrMagnitude > 0.1f ? 18f : 3f);
            if (legsA) legsA.localRotation = Quaternion.AngleAxis(wig, legsA.parent.InverseTransformDirection(transform.up)) * legsA0;
            if (legsB) legsB.localRotation = Quaternion.AngleAxis(-wig, legsB.parent.InverseTransformDirection(transform.up)) * legsB0;
            if (bodyT) bodyT.localPosition = body0 + bodyT.parent.InverseTransformDirection(transform.up) * (Mathf.Abs(Mathf.Sin(Time.time * 18f)) * (horiz.sqrMagnitude > 0.1f ? 0.04f : 0.01f));
        }
    }

    /// <summary>Poison spore cloud: lingers a few seconds and hurts while you stand in it.</summary>
    public class SporeCloud : MonoBehaviour
    {
        float radius, until, dps, nextPuff; bool slow; Color a = Mat.Hex("#B46BFF"), b = Mat.Hex("#C9F04A");
        public static void Create(Vector3 pos, float radius, float life, float dps, Color? colA = null, Color? colB = null, bool slow = false)
        {
            var g = new GameObject("SporeCloud"); g.transform.position = pos;
            var c = g.AddComponent<SporeCloud>(); c.radius = radius; c.until = Time.time + life; c.dps = dps; c.slow = slow;
            if (colA.HasValue) c.a = colA.Value;
            if (colB.HasValue) c.b = colB.Value;
            if (dps <= 0 && slow)   // web: sticky strands on the floor
            {
                var m = Mat.Get(Mat.Hex("#F4F4FA"), 0.7f, new Color(0.25f, 0.25f, 0.3f));
                for (int k = 0; k < 8; k++)
                    Geo.Prim(PrimitiveType.Cube, g.transform, "Strand", Vector3.up * 0.05f, new Vector3(0.05f, 0.03f, radius * 2f), m).transform.localRotation = Quaternion.Euler(0, k * 22.5f, 0);
                for (int r = 1; r <= 3; r++)
                    for (int k = 0; k < 16; k++)
                    {
                        float ang = (k + 0.5f) * 22.5f * Mathf.Deg2Rad, rr = radius * r / 3.3f;
                        Geo.Prim(PrimitiveType.Cube, g.transform, "Ring", new Vector3(Mathf.Sin(ang) * rr, 0.06f, Mathf.Cos(ang) * rr), new Vector3(rr * 0.4f, 0.03f, 0.04f), m)
                            .transform.localRotation = Quaternion.Euler(0, (k + 0.5f) * 22.5f + 90f, 0);
                    }
            }
            else Fx.Splat(pos, radius * 2.2f, "slime_b");
        }
        void Update()
        {
            if (Time.time > until) { Destroy(gameObject); return; }
            if (Time.time > nextPuff)
            {
                nextPuff = Time.time + 0.2f;
                if (dps > 0) Fx.Burst(transform.position + Random.insideUnitSphere * radius * 0.6f + Vector3.up * 0.6f, a, 4, 0.6f, 1.1f, 1.2f, -0.05f, "fx_soft", false, b, radius * 0.5f);
            }
            var p = SewerGame.Instance ? SewerGame.Instance.Player : null;
            if (p && !p.Hp.Dead)
            {
                Vector3 d = p.transform.position - transform.position;
                if (Mathf.Abs(d.y) < 2f && new Vector3(d.x, 0, d.z).magnitude < radius)
                {
                    p.Hp.Drain(dps * Time.deltaTime);
                    if (slow) p.SlowUntil = Time.time + 0.25f;
                }
            }
        }
    }

    /// <summary>Goo ball spat by a boss: flies in an arc, splashes, hurts if it lands near you.</summary>
    public class GooShot : MonoBehaviour
    {
        Vector3 a, b; float t, dur, dmg, size = 0.55f; Color col; bool rock;
        public static void Launch(Vector3 from, Vector3 to, Color c, float dmg, float dur, float size = 0.55f, bool rock = false)
        {
            var g = Geo.Prim(PrimitiveType.Sphere, null, rock ? "Rock" : "GooShot", from, Vector3.one * size, rock ? Mat.Get(c, 0.15f) : Mat.Get(c, 0.6f, c * 0.5f));
            var s = g.AddComponent<GooShot>(); s.a = from; s.b = to; s.dur = dur; s.dmg = dmg; s.col = c; s.size = size; s.rock = rock;
            if (!rock)
            {
                var tr = g.AddComponent<TrailRenderer>(); tr.time = 0.25f; tr.widthMultiplier = size * 0.65f; tr.sharedMaterial = Fx.FxMat("fx_soft", true);
                tr.startColor = c; tr.endColor = new Color(c.r, c.g, c.b, 0);
            }
        }
        void Update()
        {
            t += Time.deltaTime / dur;
            float h = 3f + (a - b).magnitude * 0.12f;
            transform.position = Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * h;
            if (rock) transform.Rotate(400f * Time.deltaTime, 250f * Time.deltaTime, 0);
            else transform.localScale = Vector3.one * (size + Mathf.Sin(Time.time * 25f) * 0.05f);
            if (t < 1) return;
            float rad = rock ? 2.2f : 1.5f;
            if (rock)
            {
                Fx.Burst(b + Vector3.up * 0.3f, new Color(0.6f, 0.55f, 0.5f, 0.9f), 22, 6f, 0.6f, 0.7f, 0.2f, "fx_soft");
                Fx.Burst(b + Vector3.up * 0.3f, col, 10, 7f, 0.3f, 0.6f, 2f, "fx_blob", false);
                Fx.Pop(b + Vector3.up * 1.2f, "hit_wham", 1.2f);
                if (SewerGame.Instance) SewerGame.Instance.Shake(0.25f);
            }
            else
            {
                Fx.Burst(b + Vector3.up * 0.2f, col, 16, 5f, 0.3f, 0.6f, 1.5f, "fx_blob", false);
                Fx.Splat(b, 1.8f, "slime_a");
            }
            var p = SewerGame.Instance ? SewerGame.Instance.Player : null;
            if (p && !p.Hp.Dead && (p.transform.position - b).sqrMagnitude < rad * rad) { p.Hp.Hit(dmg); p.Knock((p.transform.position - b).normalized * (rock ? 9f : 5f)); }
            Destroy(gameObject);
        }
    }

    /// <summary>Room guardian. Wakes up when you enter its room. Telegraphs a ground slam.</summary>
    public class Boss : Enemy
    {
        public string Title;
        public RoomInfo Room;
        public bool Awake_;
        public System.Action OnDefeated;

        float speed, slamDmg, slamR, nextAttack;
        bool attacking;
        Transform body, armL, armR;
        Vector3 bodyScale0 = new Vector3(1.5f, 1.6f, 1.3f);
        Quaternion armL0, armR0;
        static int modelIdx;
        GameObject warn;
        protected override float KnockScale => 0.05f;
        protected override bool Busy => attacking;
        protected override float FlinchAngle => 12f;
        protected override float StaggerTime => 0.12f;
        float scale = 1f;
        int lastAttack = -1;

        public static Boss Spawn(RoomInfo room, string title, float hp, float scale, Color color, Transform parent)
        {
            var g = new GameObject($"Boss_{title}");
            g.transform.SetParent(parent, false);
            Vector3 toRing = Vector3.ProjectOnPlane(room.Center, Vector3.up).normalized;
            Vector3 pos = room.Kind == RoomKind.Arena ? room.Center + new Vector3(0, 0.2f, -5f) : room.Center - toRing * (room.Size * 0.2f) + Vector3.up * 0.2f;
            g.transform.position = pos;
            if (toRing.sqrMagnitude > 0.1f) g.transform.rotation = Quaternion.LookRotation(toRing);
            var cc = g.AddComponent<CharacterController>();
            cc.height = 1.8f * scale; cc.radius = 0.7f * scale; cc.center = new Vector3(0, cc.height / 2, 0);
            cc.stepOffset = 0.55f;
            var h = g.AddComponent<Health>(); h.ResetHealth(hp);
            var b = g.AddComponent<Boss>();
            b.Title = title; b.Room = room;
            b.speed = 3.2f / Mathf.Sqrt(scale) + 0.6f; b.slamDmg = 14f + 6f * scale; b.slamR = 2.6f * scale;
            b.scale = scale;
            b.BuildVisual(scale, color);
            Geo.SetLayer(g, Geo.CamIgnoreLayer);
            h.Died += b.Defeated;
            return b;
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = FindDeep(c, n); if (r) return r; }
            return null;
        }

        /// <summary>Which body and which attack set this boss gets (by its name).</summary>
        enum Kind { Slug, Rat, Worm, Mold, Crab, Troll, King, Toad, Roach, Octo, Spider, Bat }
        Kind kind;
        Transform[] segments; Vector3[] segment0;
        static Kind KindOf(string title) =>
            title.Contains("King") ? Kind.King : title.Contains("Slug") ? Kind.Slug : title.Contains("Toad") ? Kind.Toad :
            title.Contains("Roach") ? Kind.Roach : title.Contains("Octopus") ? Kind.Octo : title.Contains("Spider") ? Kind.Spider :
            title.Contains("Bat") ? Kind.Bat : title.Contains("Rat") ? Kind.Rat :
            title.Contains("Worm") ? Kind.Worm : title.Contains("Mold") ? Kind.Mold : title.Contains("Crab") ? Kind.Crab : Kind.Troll;

        // extra rig parts for the procedural bosses
        Transform tongue, tongueMesh, tongueTip, wingL, wingR;
        Quaternion wingL0, wingR0;
        readonly List<(Transform t, Quaternion r0, float ph)> legs = new(), wiggles = new();
        readonly List<(Transform t, Vector3 s0)> eyes = new();
        Vector3 lastPos; float moveAmt, nextDrip;

        Transform Pivot(Transform parent, string n, Vector3 pos, Vector3 euler = default)
        {
            var t = new GameObject(n).transform; t.SetParent(parent, false); t.localPosition = pos; t.localRotation = Quaternion.Euler(euler); return t;
        }
        static GameObject P(PrimitiveType pt, Transform parent, string n, Vector3 pos, Vector3 sc, Material m, Vector3 euler = default)
        {
            var g = Geo.Prim(pt, parent, n, pos, sc, m);
            if (euler != default) g.transform.localRotation = Quaternion.Euler(euler);
            return g;
        }
        /// <summary>A capsule stretched between two local points.</summary>
        static GameObject Bone(Transform parent, string n, Vector3 a, Vector3 b, float thick, Material m)
        {
            var g = Geo.Prim(PrimitiveType.Capsule, parent, n, (a + b) * 0.5f, new Vector3(thick, (b - a).magnitude * 0.5f, thick), m);
            g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            return g;
        }
        void NewVisual(float s) { visual = new GameObject("Visual").transform; visual.SetParent(transform, false); visual.localScale = Vector3.one * s; }
        void CollectEyes()
        {
            eyes.Clear();
            foreach (var t in visual.GetComponentsInChildren<Transform>())
                if (t.name.StartsWith("Eye") && !t.name.Contains("Pupil")) eyes.Add((t, t.localScale));
        }

        // ---------------------------------------------------------------- new boss bodies
        void BuildToad(float s, Color color)
        {
            NewVisual(s * 0.95f);
            var skin = Mat.Get(color, 0.55f); var light = Mat.Get(Color.Lerp(color, Mat.Hex("#FFF3B0"), 0.55f), 0.5f); var wart = Mat.Get(color * 0.6f, 0.4f);
            var eyeM = Mat.Get(Mat.Hex("#FFD23A"), 0.7f, Mat.Hex("#FF9A00") * 0.6f); var black = Mat.Get(Mat.Hex("#140C10"), 0.3f);
            var mouthM = Mat.Get(Mat.Hex("#5A1030"), 0.3f); var pink = Mat.Get(Mat.Hex("#FF5C93"), 0.6f, Mat.Hex("#FF5C93") * 0.15f);
            body = Pivot(visual, "Body", new Vector3(0, 0.75f, 0));
            P(PrimitiveType.Sphere, body, "Skin", Vector3.zero, new Vector3(1.9f, 1.2f, 1.7f), skin);
            P(PrimitiveType.Sphere, body, "Belly", new Vector3(0, -0.2f, 0.35f), new Vector3(1.5f, 0.85f, 1.1f), light);
            P(PrimitiveType.Sphere, body, "Throat", new Vector3(0, -0.32f, 0.62f), new Vector3(0.9f, 0.5f, 0.6f), light);
            P(PrimitiveType.Sphere, body, "Mouth", new Vector3(0, -0.04f, 0.8f), new Vector3(1.3f, 0.07f, 0.25f), mouthM);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                P(PrimitiveType.Sphere, body, "Socket", new Vector3(0.45f * sd, 0.5f, 0.42f), Vector3.one * 0.6f, skin);
                P(PrimitiveType.Sphere, body, "Eye", new Vector3(0.45f * sd, 0.6f, 0.58f), Vector3.one * 0.44f, eyeM);
                P(PrimitiveType.Sphere, body, "Pupil", new Vector3(0.45f * sd, 0.62f, 0.79f), new Vector3(0.3f, 0.11f, 0.08f), black);
                var arm = Pivot(visual, sd < 0 ? "ArmL" : "ArmR", new Vector3(0.65f * sd, 0.75f, 0.6f));
                Bone(arm, "Forearm", Vector3.zero, new Vector3(0.1f * sd, -0.55f, 0.15f), 0.24f, skin);
                P(PrimitiveType.Sphere, arm, "Hand", new Vector3(0.12f * sd, -0.65f, 0.28f), new Vector3(0.42f, 0.1f, 0.42f), skin);
                if (sd < 0) { armL = arm; armL0 = arm.localRotation; } else { armR = arm; armR0 = arm.localRotation; }
                P(PrimitiveType.Sphere, visual, "Thigh", new Vector3(0.85f * sd, 0.4f, -0.35f), new Vector3(0.75f, 0.65f, 0.95f), skin);
                P(PrimitiveType.Sphere, visual, "Foot", new Vector3(1.0f * sd, 0.06f, 0.05f), new Vector3(0.5f, 0.1f, 0.85f), skin);
            }
            for (int k = 0; k < 14; k++)   // warts on its back
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) + 0.2f; d.z = -Mathf.Abs(d.z); d.Normalize();
                P(PrimitiveType.Sphere, body, "Wart", Vector3.Scale(d, new Vector3(0.92f, 0.58f, 0.82f)), Vector3.one * Random.Range(0.12f, 0.24f), wart);
            }
            tongue = Pivot(body, "Tongue", new Vector3(0, -0.06f, 0.82f));
            tongueMesh = P(PrimitiveType.Cube, tongue, "TongueMesh", Vector3.zero, new Vector3(0.24f, 0.08f, 0.01f), pink).transform;
            tongueTip = P(PrimitiveType.Sphere, tongue, "Tip", Vector3.zero, new Vector3(0.42f, 0.22f, 0.42f), pink).transform;
            tongue.gameObject.SetActive(false);
            bodyScale0 = body.localScale;
        }

        void BuildRoach(float s, Color color)
        {
            NewVisual(s * 0.9f);
            var shell = Mat.Get(color, 0.9f); var dark = Mat.Get(color * 0.45f, 0.6f); var legM = Mat.Get(Mat.Hex("#2A1810"), 0.4f);
            var eyeM = Mat.Get(Mat.Hex("#1A0A0A"), 0.95f, new Color(0.8f, 0.1f, 0.05f) * 0.6f);
            var wingM = Mat.Get(Color.Lerp(color, Mat.Hex("#FFD9A0"), 0.35f), 0.95f);
            body = Pivot(visual, "Body", new Vector3(0, 0.6f, 0));
            P(PrimitiveType.Sphere, body, "Shell", new Vector3(0, 0.02f, -0.25f), new Vector3(1.3f, 0.6f, 2.2f), shell);
            P(PrimitiveType.Sphere, body, "Underside", new Vector3(0, -0.15f, -0.2f), new Vector3(1.1f, 0.4f, 1.9f), dark);
            for (int k = 0; k < 5; k++) P(PrimitiveType.Cube, body, "Segment", new Vector3(0, 0.05f, -0.75f - k * 0.2f), new Vector3(1.05f - k * 0.12f, 0.5f - k * 0.05f, 0.04f), dark);
            P(PrimitiveType.Sphere, body, "Shield", new Vector3(0, 0.12f, 0.72f), new Vector3(1.05f, 0.38f, 0.65f), shell);
            P(PrimitiveType.Sphere, body, "Head", new Vector3(0, -0.05f, 1.0f), new Vector3(0.7f, 0.48f, 0.55f), dark);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                P(PrimitiveType.Sphere, body, "Eye", new Vector3(0.26f * sd, 0.05f, 1.12f), new Vector3(0.22f, 0.26f, 0.2f), eyeM);
                var mand = Pivot(body, sd < 0 ? "ArmL" : "ArmR", new Vector3(0.15f * sd, -0.18f, 1.2f));
                Bone(mand, "Mandible", Vector3.zero, new Vector3(-0.12f * sd, -0.04f, 0.3f), 0.09f, legM);
                if (sd < 0) { armL = mand; armL0 = mand.localRotation; } else { armR = mand; armR0 = mand.localRotation; }
                var ant = Pivot(body, "Antenna", new Vector3(0.15f * sd, 0.12f, 1.18f), new Vector3(-30f, 25f * sd, 0));
                Bone(ant, "AntSeg", Vector3.zero, new Vector3(0, 0.1f, 0.8f), 0.04f, legM);
                Bone(ant, "AntSeg", new Vector3(0, 0.1f, 0.8f), new Vector3(0.15f * sd, -0.1f, 1.6f), 0.035f, legM);
                wiggles.Add((ant, ant.localRotation, sd));
                var w = Pivot(body, sd < 0 ? "WingL" : "WingR", new Vector3(0.18f * sd, 0.3f, 0.45f));
                P(PrimitiveType.Sphere, w, "Wing", new Vector3(0.3f * sd, 0, -0.85f), new Vector3(0.75f, 0.05f, 1.7f), wingM, new Vector3(0, -8f * sd, 0));
                if (sd < 0) { wingL = w; wingL0 = w.localRotation; } else { wingR = w; wingR0 = w.localRotation; }
                for (int l = 0; l < 3; l++)
                {
                    var leg = Pivot(body, "Leg", new Vector3(0.45f * sd, -0.12f, 0.45f - l * 0.55f), new Vector3(0, sd * (60f + l * 30f), 0));
                    Bone(leg, "Femur", Vector3.zero, new Vector3(0, 0.3f, 0.55f), 0.09f, legM);
                    Bone(leg, "Tibia", new Vector3(0, 0.3f, 0.55f), new Vector3(0, -0.5f, 1.0f), 0.07f, legM);
                    for (int sp = 0; sp < 2; sp++) Bone(leg, "Spine", new Vector3(0, 0.1f - sp * 0.3f, 0.7f + sp * 0.15f), new Vector3(0, 0.15f - sp * 0.3f, 0.95f + sp * 0.15f), 0.025f, legM);
                    legs.Add((leg, leg.localRotation, l * 2.1f + (sd > 0 ? Mathf.PI : 0)));
                }
            }
            bodyScale0 = body.localScale;
        }

        void BuildOcto(float s, Color color)
        {
            NewVisual(s * 0.9f);
            var skin = Mat.Get(color, 0.65f); var light = Mat.Get(Color.Lerp(color, Color.white, 0.5f), 0.55f); var spot = Mat.Get(color * 0.6f, 0.5f);
            var eyeM = Mat.Get(Mat.Hex("#FFF4C2"), 0.8f, Mat.Hex("#FFD23A") * 0.5f); var black = Mat.Get(Mat.Hex("#140C10"), 0.3f);
            body = Pivot(visual, "Body", new Vector3(0, 1.25f, 0));
            P(PrimitiveType.Sphere, body, "Mantle", new Vector3(0, 0.45f, -0.3f), new Vector3(1.6f, 1.9f, 1.6f), skin, new Vector3(-18f, 0, 0));
            for (int k = 0; k < 12; k++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y); d.z = -Mathf.Abs(d.z) * 0.8f; d.Normalize();
                P(PrimitiveType.Sphere, body, "Spot", new Vector3(0, 0.45f, -0.3f) + Vector3.Scale(d, new Vector3(0.78f, 0.93f, 0.78f)), new Vector3(0.24f, 0.24f, 0.24f) * Random.Range(0.6f, 1.2f), spot);
            }
            P(PrimitiveType.Sphere, body, "Face", new Vector3(0, -0.3f, 0.25f), new Vector3(1.35f, 0.95f, 1.05f), skin);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                P(PrimitiveType.Sphere, body, "Eye", new Vector3(0.4f * sd, -0.1f, 0.66f), Vector3.one * 0.44f, eyeM);
                P(PrimitiveType.Sphere, body, "Pupil", new Vector3(0.4f * sd, -0.1f, 0.87f), new Vector3(0.3f, 0.09f, 0.06f), black);
                P(PrimitiveType.Capsule, body, "Brow", new Vector3(0.4f * sd, 0.17f, 0.72f), new Vector3(0.1f, 0.26f, 0.1f), skin, new Vector3(0, 0, 90f - 18f * sd));
            }
            P(PrimitiveType.Capsule, body, "Siphon", new Vector3(0.62f, -0.45f, 0.4f), new Vector3(0.2f, 0.25f, 0.2f), light, new Vector3(0, 0, -60f));
            for (int k = 0; k < 8; k++)
            {
                float a = k * 45f + 22.5f;
                var root = Pivot(visual, "Tentacle", Quaternion.Euler(0, a, 0) * new Vector3(0, 0.6f, 0.5f), new Vector3(20f, a, 0));
                Transform prev = root;
                for (int j = 0; j < 4; j++)
                {
                    var seg = Pivot(prev, "Seg", j == 0 ? Vector3.zero : new Vector3(0, -0.05f, 0.42f), new Vector3(12f, 0, 0));
                    float sz = 0.48f - j * 0.08f;
                    P(PrimitiveType.Sphere, seg, "Flesh", new Vector3(0, 0, 0.2f), new Vector3(sz, sz * 0.85f, 0.55f), skin);
                    P(PrimitiveType.Sphere, seg, "Sucker", new Vector3(0, -sz * 0.38f, 0.2f), new Vector3(sz * 0.45f, 0.06f, sz * 0.45f), light);
                    wiggles.Add((seg, seg.localRotation, k * 0.8f + j * 0.7f));
                    prev = seg;
                }
                if (k == 0) { armR = root; armR0 = root.localRotation; }
                else if (k == 7) { armL = root; armL0 = root.localRotation; }
            }
            bodyScale0 = body.localScale;
        }

        void BuildSpider(float s, Color color)
        {
            NewVisual(s * 0.85f);
            var skin = Mat.Get(color, 0.5f); var dark = Mat.Get(color * 0.35f, 0.45f);
            var mark = Mat.Get(Mat.Hex("#FF2E4D"), 0.5f, Mat.Hex("#FF2E4D") * 0.4f);
            var eyeM = Mat.Get(Mat.Hex("#FF1A1A"), 0.9f, new Color(1f, 0.1f, 0.1f) * 1.2f); var fang = Mat.Get(Mat.Hex("#E8E0D0"), 0.6f);
            body = Pivot(visual, "Body", new Vector3(0, 1.0f, 0));
            P(PrimitiveType.Sphere, body, "Abdomen", new Vector3(0, 0.3f, -0.95f), new Vector3(1.55f, 1.35f, 1.85f), skin);
            P(PrimitiveType.Sphere, body, "Mark", new Vector3(0, 0.95f, -0.78f), new Vector3(0.38f, 0.1f, 0.38f), mark);
            P(PrimitiveType.Sphere, body, "Mark", new Vector3(0, 0.93f, -1.18f), new Vector3(0.38f, 0.1f, 0.38f), mark);
            for (int k = 0; k < 16; k++)
            {
                var d = Random.onUnitSphere; d.z = -Mathf.Abs(d.z); d.y = Mathf.Abs(d.y) * 0.8f; d.Normalize();
                Vector3 at = new Vector3(0, 0.3f, -0.95f) + Vector3.Scale(d, new Vector3(0.76f, 0.66f, 0.9f));
                Bone(body, "Hair", at, at + d * 0.2f, 0.03f, dark);
            }
            P(PrimitiveType.Sphere, body, "Thorax", new Vector3(0, 0, 0.25f), new Vector3(1.05f, 0.75f, 1.05f), dark);
            P(PrimitiveType.Sphere, body, "Head", new Vector3(0, 0.05f, 0.78f), new Vector3(0.72f, 0.6f, 0.55f), dark);
            foreach (var (x, y, z, r) in new[] { (0.13f, 0.14f, 1.03f, 0.17f), (0.3f, 0.2f, 0.96f, 0.11f), (0.08f, 0.32f, 0.97f, 0.08f), (0.23f, 0.33f, 0.92f, 0.08f) })
                for (int sd = -1; sd <= 1; sd += 2) P(PrimitiveType.Sphere, body, "Eye", new Vector3(x * sd, y, z), Vector3.one * r, eyeM);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var ch = Pivot(body, sd < 0 ? "ArmL" : "ArmR", new Vector3(0.15f * sd, -0.12f, 0.98f));
                P(PrimitiveType.Capsule, ch, "Chelicera", new Vector3(0, -0.1f, 0.05f), new Vector3(0.15f, 0.18f, 0.15f), dark);
                P(PrimitiveType.Capsule, ch, "Fang", new Vector3(-0.03f * sd, -0.32f, 0.12f), new Vector3(0.06f, 0.12f, 0.06f), fang, new Vector3(-25f, 0, 0));
                if (sd < 0) { armL = ch; armL0 = ch.localRotation; } else { armR = ch; armR0 = ch.localRotation; }
                for (int l = 0; l < 4; l++)
                {
                    var leg = Pivot(body, "Leg", new Vector3(0.38f * sd, 0, 0.5f - l * 0.22f), new Vector3(0, sd * (35f + l * 35f), 0));
                    Vector3 knee = new Vector3(0, 0.6f, 0.7f), foot = new Vector3(0, -0.98f, 1.35f);
                    Bone(leg, "Femur", Vector3.zero, knee, 0.12f, skin);
                    P(PrimitiveType.Sphere, leg, "Knee", knee, Vector3.one * 0.16f, dark);
                    Bone(leg, "Tibia", knee, foot, 0.09f, dark);
                    for (int b = 1; b < 4; b++) P(PrimitiveType.Sphere, leg, "Band", Vector3.Lerp(knee, foot, b * 0.25f), Vector3.one * 0.11f, skin);
                    legs.Add((leg, leg.localRotation, l * 1.6f + (sd > 0 ? Mathf.PI : 0)));
                }
            }
            bodyScale0 = body.localScale;
        }

        void BuildBat(float s, Color color)
        {
            NewVisual(s * 0.85f);
            var fur = Mat.Get(color, 0.3f); var light = Mat.Get(Color.Lerp(color, Color.white, 0.35f), 0.3f); var dark = Mat.Get(color * 0.4f, 0.3f);
            var membrane = Mat.Get(Color.Lerp(color, Mat.Hex("#3A1030"), 0.55f), 0.55f); var pink = Mat.Get(Mat.Hex("#FF8FB8"), 0.5f);
            var eyeM = Mat.Get(Mat.Hex("#FFE14A"), 0.9f, Mat.Hex("#FFB800") * 0.9f); var fang = Mat.Get(Mat.Hex("#F4EED8"), 0.6f);
            body = Pivot(visual, "Body", new Vector3(0, 1.3f, 0));
            P(PrimitiveType.Sphere, body, "Fur", Vector3.zero, new Vector3(1.2f, 1.45f, 1.05f), fur);
            P(PrimitiveType.Sphere, body, "Chest", new Vector3(0, -0.1f, 0.33f), new Vector3(0.8f, 0.95f, 0.5f), light);
            P(PrimitiveType.Sphere, body, "Head", new Vector3(0, 0.85f, 0.15f), new Vector3(0.95f, 0.8f, 0.85f), fur);
            P(PrimitiveType.Sphere, body, "Snout", new Vector3(0, 0.74f, 0.55f), new Vector3(0.48f, 0.32f, 0.32f), dark);
            P(PrimitiveType.Sphere, body, "Nose", new Vector3(0, 0.86f, 0.7f), new Vector3(0.18f, 0.24f, 0.08f), pink);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                P(PrimitiveType.Sphere, body, "Ear", new Vector3(0.33f * sd, 1.4f, 0.08f), new Vector3(0.34f, 0.8f, 0.15f), fur, new Vector3(0, 0, -20f * sd));
                P(PrimitiveType.Sphere, body, "EarIn", new Vector3(0.33f * sd, 1.38f, 0.15f), new Vector3(0.2f, 0.55f, 0.06f), pink, new Vector3(0, 0, -20f * sd));
                P(PrimitiveType.Sphere, body, "Eye", new Vector3(0.23f * sd, 0.98f, 0.5f), Vector3.one * 0.2f, eyeM);
                P(PrimitiveType.Cube, body, "Fang", new Vector3(0.1f * sd, 0.58f, 0.64f), new Vector3(0.05f, 0.15f, 0.05f), fang);
                P(PrimitiveType.Sphere, body, "Foot", new Vector3(0.25f * sd, -0.78f, 0.05f), new Vector3(0.25f, 0.15f, 0.32f), dark);
                var w = Pivot(body, sd < 0 ? "ArmL" : "ArmR", new Vector3(0.5f * sd, 0.35f, 0));
                Vector3 elbow = new Vector3(1.1f * sd, 0.55f, -0.05f);
                Bone(w, "Arm", Vector3.zero, elbow, 0.09f, dark);
                for (int fi = 0; fi < 3; fi++)
                    Bone(w, "Finger", elbow, new Vector3((1.95f + fi * 0.15f) * sd, 0.45f - fi * 0.6f, -0.1f), 0.06f, dark);
                P(PrimitiveType.Sphere, w, "Membrane", new Vector3(1.2f * sd, 0.05f, -0.08f), new Vector3(2.0f, 1.15f, 0.05f), membrane);
                P(PrimitiveType.Sphere, w, "Membrane", new Vector3(1.85f * sd, -0.25f, -0.1f), new Vector3(0.9f, 1.0f, 0.05f), membrane);
                P(PrimitiveType.Capsule, w, "Claw", elbow + Vector3.up * 0.12f, new Vector3(0.05f, 0.1f, 0.05f), fang);
                if (sd < 0) { armL = wingL = w; armL0 = wingL0 = w.localRotation; } else { armR = wingR = w; armR0 = wingR0 = w.localRotation; }
            }
            bodyScale0 = body.localScale;
        }

        bool BuildModel(float s, Color color)
        {
            kind = KindOf(Title);
            switch (kind)
            {
                case Kind.Crab: BuildCrab(s, color); CollectEyes(); return true;
                case Kind.Worm: BuildWorm(s, color); CollectEyes(); return true;
                case Kind.Toad: BuildToad(s, color); CollectEyes(); return true;
                case Kind.Roach: BuildRoach(s, color); CollectEyes(); return true;
                case Kind.Octo: BuildOcto(s, color); CollectEyes(); return true;
                case Kind.Spider: BuildSpider(s, color); CollectEyes(); return true;
                case Kind.Bat: BuildBat(s, color); CollectEyes(); return true;
            }
            bool rat = kind == Kind.King || kind == Kind.Rat;
            string name = rat ? "Boss_RatKing" : kind == Kind.Troll ? "Boss_Gator" : "Boss_Blob";
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            visual.localScale = Vector3.one * s * (kind == Kind.Rat ? 0.75f : 0.9f);
            var model = PropLib.SpawnMob(name, visual);
            if (!model) { Object.Destroy(visual.gameObject); return false; }
            if (kind != Kind.King)   // tint skin to the boss colour
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.materials;
                    foreach (var m in mats)
                    {
                        string n = m.name;
                        Color c = n.StartsWith("SkinLight") ? Color.Lerp(color, Color.white, 0.55f) : n.StartsWith("SkinDark") ? color * 0.45f : n.StartsWith("Skin") ? color : default;
                        if (c != default) { c.a = 1; m.SetColor("_BaseColor", c); }
                    }
                    r.materials = mats;
                }
            body = FindDeep(model.transform, "Body"); armL = FindDeep(model.transform, "ArmL"); armR = FindDeep(model.transform, "ArmR");
            if (body) bodyScale0 = body.localScale;
            if (armL) armL0 = armL.localRotation;
            if (armR) armR0 = armR.localRotation;
            if (kind == Kind.Rat)   // the baron: top hat and monocle
            {
                var head = FindDeep(model.transform, "Head"); if (!head) head = body;
                if (head)
                {
                    var hatM = Mat.Get(Mat.Hex("#1A1420"), 0.5f); var band = Mat.Get(Mat.Hex("#C8102E"), 0.5f);
                    var hat = Pivot(visual, "Hat", visual.InverseTransformPoint(head.position) + new Vector3(0, 0.55f, 0), new Vector3(-8f, 0, 10f));
                    P(PrimitiveType.Cylinder, hat, "Brim", Vector3.zero, new Vector3(0.9f, 0.03f, 0.9f), hatM);
                    P(PrimitiveType.Cylinder, hat, "Top", new Vector3(0, 0.35f, 0), new Vector3(0.58f, 0.35f, 0.58f), hatM);
                    P(PrimitiveType.Cylinder, hat, "Band", new Vector3(0, 0.08f, 0), new Vector3(0.6f, 0.06f, 0.6f), band);
                    hat.SetParent(head, true);
                }
            }
            if (kind == Kind.Troll && body)   // moss and barnacles on its back
            {
                var moss = Mat.Get(Mat.Hex("#4E7A2A"), 0.2f); var shellM = Mat.Get(Mat.Hex("#D8D0B8"), 0.4f);
                for (int k = 0; k < 10; k++)
                {
                    var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) + 0.3f; d.z = -Mathf.Abs(d.z); d.Normalize();
                    P(PrimitiveType.Sphere, visual, k % 3 == 0 ? "Barnacle" : "Moss", Vector3.Scale(d, new Vector3(0.8f, 0.7f, 0.8f)) + Vector3.up * 0.7f, k % 3 == 0 ? Vector3.one * 0.2f : new Vector3(0.45f, 0.12f, 0.45f), k % 3 == 0 ? shellM : moss);
                }
            }
            if (kind == Kind.Mold && body)   // mould caps all over its back
            {
                var cap = Mat.Get(Mat.Hex("#C9F04A"), 0.4f, Mat.Hex("#3A5A00"));
                for (int k = 0; k < 9; k++)
                {
                    var m = Geo.Prim(PrimitiveType.Sphere, visual, "Mould", Quaternion.Euler(-20f - Random.Range(0, 60f), Random.Range(110f, 250f), 0) * new Vector3(0, 0.9f, 0.75f) + Vector3.up * 0.4f, new Vector3(0.35f, 0.15f, 0.35f) * Random.Range(0.6f, 1.2f), cap);
                    wiggles.Add((m.transform, m.transform.localRotation, k));
                }
            }
            CollectEyes();
            return true;
        }

        void BuildCrab(float s, Color color)
        {
            var shell = Mat.Get(color, 0.45f);
            var shellLight = Mat.Get(Color.Lerp(color, Color.white, 0.45f), 0.4f);
            var dark = Mat.Get(color * 0.45f, 0.3f);
            var eye = Mat.Get(Color.white, 0.6f, new Color(1f, 0.25f, 0.1f));
            var black = Mat.Get(Mat.Hex("#140C10"), 0.3f);
            var rust = Mat.Get(Mat.Hex("#8A4A2A"), 0.25f);
            visual = new GameObject("Visual").transform; visual.SetParent(transform, false); visual.localScale = Vector3.one * s;
            body = new GameObject("Body").transform; body.SetParent(visual, false); body.localPosition = new Vector3(0, 0.6f, 0);
            Geo.Prim(PrimitiveType.Sphere, body, "Shell", Vector3.zero, new Vector3(1.8f, 0.75f, 1.35f), shell);
            Geo.Prim(PrimitiveType.Sphere, body, "Belly", new Vector3(0, -0.15f, 0.1f), new Vector3(1.5f, 0.45f, 1.1f), shellLight);
            for (int k = 0; k < 6; k++)   // rust patches and rivets
                Geo.Prim(PrimitiveType.Sphere, body, "Rust", new Vector3(Random.Range(-0.6f, 0.6f), 0.3f, Random.Range(-0.4f, 0.3f)), new Vector3(0.35f, 0.08f, 0.25f), rust);
            bodyScale0 = body.localScale;
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var stalk = Geo.Prim(PrimitiveType.Capsule, body, "Stalk", new Vector3(0.22f * sd, 0.45f, 0.45f), new Vector3(0.08f, 0.18f, 0.08f), dark);
                Geo.Prim(PrimitiveType.Sphere, body, "Eye", new Vector3(0.22f * sd, 0.68f, 0.47f), Vector3.one * 0.2f, eye);
                Geo.Prim(PrimitiveType.Sphere, body, "Pupil", new Vector3(0.22f * sd, 0.7f, 0.56f), Vector3.one * 0.08f, black);
                for (int l = 0; l < 3; l++)
                {
                    var leg = Pivot(visual, "Leg", new Vector3(0.6f * sd, 0.55f, -0.35f + l * 0.35f), new Vector3(0, sd * 90f, 0));
                    Bone(leg, "Upper", Vector3.zero, new Vector3(0, 0.25f, 0.5f), 0.13f, dark);
                    Bone(leg, "Lower", new Vector3(0, 0.25f, 0.5f), new Vector3(0, -0.55f, 0.85f), 0.1f, shell);
                    legs.Add((leg, leg.localRotation, l * 2f + (sd > 0 ? Mathf.PI : 0)));
                }
                var arm = new GameObject(sd < 0 ? "ArmL" : "ArmR").transform; arm.SetParent(visual, false); arm.localPosition = new Vector3(0.7f * sd, 0.75f, 0.55f);
                Geo.Prim(PrimitiveType.Capsule, arm, "Upper", new Vector3(0.15f * sd, 0, 0.3f), new Vector3(0.22f, 0.32f, 0.22f), shell).transform.localRotation = Quaternion.Euler(80, 0, 0);
                var claw = new GameObject("Claw").transform; claw.SetParent(arm, false); claw.localPosition = new Vector3(0.2f * sd, 0, 0.75f);
                Geo.Prim(PrimitiveType.Sphere, claw, "Palm", Vector3.zero, new Vector3(0.55f, 0.45f, 0.6f), shell);
                Geo.Prim(PrimitiveType.Sphere, claw, "PincerTop", new Vector3(0, 0.12f, 0.35f), new Vector3(0.22f, 0.16f, 0.5f), shellLight);
                Geo.Prim(PrimitiveType.Sphere, claw, "PincerBot", new Vector3(0, -0.1f, 0.3f), new Vector3(0.2f, 0.14f, 0.42f), shellLight);
                if (sd < 0) { armL = arm; armL0 = arm.localRotation; } else { armR = arm; armR0 = arm.localRotation; }
            }
        }

        // worm tail: segments follow the head's path (like a real snake) and are kept inside the room
        Transform tailRoot; readonly List<Vector3> path = new(); float segSpacing, visScale0; float[] segSize;

        void BuildWorm(float s, Color color)
        {
            NewVisual(s); visScale0 = s;
            var skin = Mat.Get(color, 0.8f);
            var ring = Mat.Get(color * 0.55f, 0.6f);
            var belly = Mat.Get(Color.Lerp(color, Mat.Hex("#FFE2C6"), 0.55f), 0.6f);
            var mouth = Mat.Get(Mat.Hex("#2A0A1A"), 0.2f);
            var gum = Mat.Get(Mat.Hex("#C2405E"), 0.5f);
            var tooth = Mat.Get(Mat.Hex("#F4EED8"), 0.6f);
            var eye = Mat.Get(Mat.Hex("#FFE14A"), 0.9f, new Color(1f, 0.8f, 0.1f) * 0.9f);
            var black = Mat.Get(Mat.Hex("#140C10"), 0.3f);
            var bristle = Mat.Get(color * 0.3f, 0.3f);
            var slime = Mat.Get(Mat.Hex("#B6FF3C"), 0.9f, Mat.Hex("#7CFF3A") * 0.5f);
            // ---- head
            body = Pivot(visual, "Body", new Vector3(0, 0.95f, 0.15f));
            P(PrimitiveType.Sphere, body, "Head", Vector3.zero, new Vector3(1.25f, 1.3f, 1.2f), skin);
            P(PrimitiveType.Sphere, body, "Collar", new Vector3(0, -0.04f, -0.38f), new Vector3(1.36f, 1.26f, 0.45f), ring);
            P(PrimitiveType.Sphere, body, "Chin", new Vector3(0, -0.42f, 0.15f), new Vector3(0.95f, 0.45f, 0.9f), belly);
            P(PrimitiveType.Sphere, body, "Lip", new Vector3(0, -0.02f, 0.5f), new Vector3(0.95f, 0.95f, 0.3f), gum);
            P(PrimitiveType.Sphere, body, "Mouth", new Vector3(0, -0.02f, 0.57f), new Vector3(0.74f, 0.74f, 0.2f), mouth);
            for (int ri = 0; ri < 3; ri++)   // three rings of teeth, each deeper in the throat
            {
                int n = 12 - ri * 2; float rr = 0.36f - ri * 0.08f, z = 0.62f - ri * 0.08f;
                for (int k = 0; k < n; k++)
                {
                    float a = (k + ri * 0.5f) * Mathf.PI * 2f / n;
                    var t = P(PrimitiveType.Capsule, body, "Tooth", new Vector3(Mathf.Cos(a) * rr, -0.02f + Mathf.Sin(a) * rr, z), new Vector3(0.06f, 0.09f - ri * 0.015f, 0.06f), tooth).transform;
                    t.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(-Mathf.Cos(a), -Mathf.Sin(a), 0.5f));
                }
            }
            for (int sd = -1; sd <= 1; sd += 2)
            {
                P(PrimitiveType.Sphere, body, "Brow", new Vector3(0.36f * sd, 0.55f, 0.32f), new Vector3(0.36f, 0.16f, 0.3f), ring, new Vector3(0, 0, -20f * sd));
                P(PrimitiveType.Sphere, body, "Eye", new Vector3(0.36f * sd, 0.42f, 0.4f), Vector3.one * 0.26f, eye);
                P(PrimitiveType.Sphere, body, "Pupil", new Vector3(0.36f * sd, 0.42f, 0.52f), new Vector3(0.06f, 0.18f, 0.05f), black);
                P(PrimitiveType.Sphere, body, "EyeSmall", new Vector3(0.16f * sd, 0.62f, 0.32f), Vector3.one * 0.12f, eye);
                var feeler = Pivot(body, "Feeler", new Vector3(0.22f * sd, 0.58f, 0.15f), new Vector3(-35f, 25f * sd, 0));
                Bone(feeler, "FeelerStalk", Vector3.zero, new Vector3(0, 0.15f, 0.55f), 0.06f, ring);
                P(PrimitiveType.Sphere, feeler, "FeelerTip", new Vector3(0, 0.15f, 0.58f), Vector3.one * 0.1f, slime);
                wiggles.Add((feeler, feeler.localRotation, sd * 1.7f));
            }
            P(PrimitiveType.Capsule, body, "Drool", new Vector3(0.18f, -0.42f, 0.56f), new Vector3(0.06f, 0.14f, 0.06f), slime);
            P(PrimitiveType.Sphere, body, "DroolDrop", new Vector3(0.18f, -0.58f, 0.56f), Vector3.one * 0.1f, slime);
            bodyScale0 = body.localScale;

            // ---- tail (world-space, follows the head's path)
            tailRoot = new GameObject("Tail").transform; tailRoot.SetParent(transform, false);
            const int segs = 9;
            segments = new Transform[segs]; segSize = new float[segs];
            segments[0] = body;
            for (int k = 1; k < segs; k++)
            {
                float sz = (1.05f - k * 0.075f) * s;
                var seg = new GameObject("Segment").transform; seg.SetParent(tailRoot, false); seg.localScale = Vector3.one * sz;
                P(PrimitiveType.Sphere, seg, "Flesh", Vector3.zero, new Vector3(1f, 0.92f, 1.1f), skin);
                P(PrimitiveType.Sphere, seg, "Band", new Vector3(0, 0.02f, 0.3f), new Vector3(1.05f, 0.97f, 0.22f), ring);
                P(PrimitiveType.Sphere, seg, "Belly", new Vector3(0, -0.3f, 0), new Vector3(0.82f, 0.4f, 1.0f), belly);
                P(PrimitiveType.Sphere, seg, "Shine", new Vector3(0.12f, 0.36f, 0.05f), new Vector3(0.28f, 0.1f, 0.4f), Mat.Get(Color.Lerp(color, Color.white, 0.6f), 0.95f));
                foreach (var (x, y) in new[] { (0f, 0.45f), (0.38f, 0.3f), (-0.38f, 0.3f) })
                    Bone(seg, "Bristle", new Vector3(x, y, 0), new Vector3(x * 1.4f, y + 0.22f, -0.25f), 0.035f, bristle);
                if (k == segs - 1) Bone(seg, "Stinger", new Vector3(0, 0, -0.4f), new Vector3(0, 0.25f, -1.2f), 0.18f, ring);
                segments[k] = seg; segSize[k] = sz;
            }
            segSpacing = 0.6f * s;
            Vector3 head0 = body.position;
            path.Clear(); path.Add(head0); path.Add(head0 - transform.forward * segSpacing * (segs + 2));
            UpdateTail();
        }

        Vector3 PointAlong(float d)
        {
            for (int i = 0; i < path.Count - 1; i++)
            {
                float l = Vector3.Distance(path[i], path[i + 1]);
                if (d <= l) return Vector3.Lerp(path[i], path[i + 1], l > 1e-4f ? d / l : 0);
                d -= l;
            }
            Vector3 last = path[path.Count - 1];
            Vector3 dir = path.Count > 1 ? (last - path[path.Count - 2]).normalized : -transform.forward;
            return last + dir * d;
        }

        void UpdateTail()
        {
            if (!tailRoot || !body) return;
            Vector3 head = body.position; head.y = transform.position.y;
            if (path.Count == 0 || (head - path[0]).sqrMagnitude > 0.0025f) path.Insert(0, head);
            else path[0] = head;
            float need = segSpacing * (segments.Length + 2), acc = 0;
            for (int i = 1; i < path.Count; i++)
            {
                acc += Vector3.Distance(path[i - 1], path[i]);
                if (acc > need) { path.RemoveRange(i + 1 < path.Count ? i + 1 : path.Count, path.Count - (i + 1 < path.Count ? i + 1 : path.Count)); break; }
            }
            float sc = visual ? visual.localScale.x / Mathf.Max(0.01f, visScale0) : 1f;
            float sink = visual ? visual.localPosition.y : 0;
            Vector3 prev = head;
            for (int k = 1; k < segments.Length; k++)
            {
                var seg = segments[k]; if (!seg) continue;
                float r = segSize[k] * 0.5f * sc;
                Vector3 p = PointAlong(k * segSpacing * sc);
                Vector3 fwd = prev - p; fwd.y = 0;
                Vector3 side = fwd.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, fwd.normalized) : transform.right;
                p += side * Mathf.Sin(Time.time * 5f - k * 0.8f) * 0.12f * k * moveAmt;            // slither
                p.y = transform.position.y + sink + r * 0.9f + Mathf.Max(0, Mathf.Sin(Time.time * 6f - k * 0.9f)) * 0.08f * r;
                if (Room != null)   // never through the walls
                {
                    Vector3 off = p - Room.Center; off.y = 0;
                    float lim = Room.Size * 0.47f - r;
                    if (off.magnitude > lim) { off = off.normalized * lim; p = new Vector3(Room.Center.x + off.x, p.y, Room.Center.z + off.z); }
                }
                seg.position = p;
                seg.localScale = Vector3.one * segSize[k] * sc * (1f + Mathf.Sin(Time.time * 4f - k) * 0.03f);
                Vector3 look = prev - p; look.y *= 0.3f;
                if (look.sqrMagnitude > 1e-4f) seg.rotation = Quaternion.LookRotation(look.normalized);
                prev = p;
            }
        }

        void LateUpdate() { if (kind == Kind.Worm) UpdateTail(); }

        void Arms(float swing)
        {
            if (armL) armL.localRotation = Quaternion.AngleAxis(swing, armL.parent.InverseTransformDirection(transform.right)) * armL0;
            if (armR) armR.localRotation = Quaternion.AngleAxis(swing, armR.parent.InverseTransformDirection(transform.right)) * armR0;
        }

        void BuildVisual(float s, Color color)
        {
            if (BuildModel(s, color)) return;
            var skin = Mat.Get(color, 0.35f);
            var dark = Mat.Get(color * 0.5f, 0.3f);
            var eye = Mat.Get(Color.white, 0.6f, new Color(1f, 0.2f, 0.1f) * 1.5f);
            var horn = Mat.Get(Mat.Hex("#E8DCC0"), 0.5f);
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            visual.localScale = Vector3.one * s;
            body = Geo.Prim(PrimitiveType.Sphere, visual, "Body", new Vector3(0, 0.85f, 0), new Vector3(1.5f, 1.6f, 1.3f), skin).transform;
            Geo.Prim(PrimitiveType.Sphere, body, "Belly", new Vector3(0, -0.12f, 0.3f), new Vector3(0.7f, 0.6f, 0.5f), Mat.Get(Color.Lerp(color, Color.white, 0.45f), 0.3f));
            Geo.Prim(PrimitiveType.Sphere, body, "EyeL", new Vector3(-0.2f, 0.22f, 0.42f), new Vector3(0.18f, 0.2f, 0.12f), eye);
            Geo.Prim(PrimitiveType.Sphere, body, "EyeR", new Vector3(0.2f, 0.22f, 0.42f), new Vector3(0.18f, 0.2f, 0.12f), eye);
            Geo.Prim(PrimitiveType.Cube, body, "Mouth", new Vector3(0, 0.0f, 0.47f), new Vector3(0.45f, 0.06f, 0.05f), Mat.Get(Color.black));
            for (int k = -1; k <= 1; k += 2)
            {
                var hrn = Geo.Prim(PrimitiveType.Capsule, body, "Horn", new Vector3(0.28f * k, 0.5f, 0.05f), new Vector3(0.12f, 0.2f, 0.12f), horn);
                hrn.transform.localRotation = Quaternion.Euler(0, 0, -35f * k);
                var arm = Geo.Prim(PrimitiveType.Capsule, visual, "Arm", new Vector3(0.85f * k, 0.8f, 0.1f), new Vector3(0.35f, 0.5f, 0.35f), dark);
                arm.transform.localRotation = Quaternion.Euler(0, 0, 20f * k);
                Geo.Prim(PrimitiveType.Sphere, visual, "Foot", new Vector3(0.4f * k, 0.12f, 0.15f), new Vector3(0.45f, 0.25f, 0.6f), dark);
            }
        }

        bool PlayerInRoom(Player p)
        {
            Vector3 d = p.transform.position - Room.Center;
            if (Mathf.Abs(d.y) > 3f) return false;
            d.y = 0;
            return d.magnitude < Room.Size * 0.62f;
        }

        void Update()
        {
            if (Hp.Dead) return;
            var t = Target;
            bool inRoom = t && PlayerInRoom(t);
            if (inRoom && !Awake_)
            {
                Awake_ = true;
                Hud.Message($"{Title} woke up!");
                SewerGame.Instance.ActiveBoss = this;
                StartCoroutine(Roar(t));
            }
            Vector3 horiz = Vector3.zero;
            if (Awake_ && !Stunned && !attacking && t && inRoom)
            {
                Vector3 to = t.transform.position - transform.position; to.y = 0;
                if (to.magnitude > slamR * 0.75f) horiz = to.normalized * speed;
                else if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), 6f * Time.deltaTime);
                if (Time.time > nextAttack) ChooseAttack(t, to.magnitude);
            }
            Step(horiz);
            AnimateRig();
            // idle breathing
            if (body && !attacking) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1f + Mathf.Sin(Time.time * 3f + 1f) * 0.015f, 1f + Mathf.Sin(Time.time * 3f) * 0.03f, 1f + Mathf.Sin(Time.time * 3f + 1f) * 0.015f));
            if (!attacking && kind != Kind.Bat) Arms(Mathf.Sin(Time.time * (horiz.sqrMagnitude > 0.1f ? 7f : 2f)) * (horiz.sqrMagnitude > 0.1f ? 25f : 8f));
        }

        /// <summary>Per-frame life: walking legs, swaying tentacles/antennae, flapping wings, hover, slime drips.</summary>
        void AnimateRig()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 mv = transform.position - lastPos; mv.y = 0; lastPos = transform.position;
            moveAmt = Mathf.Lerp(moveAmt, Mathf.Clamp01(mv.magnitude / dt / 5f), 1 - Mathf.Exp(-10f * dt));
            float tm = Time.time * (8f + moveAmt * 10f);
            foreach (var (t, r0, ph) in legs)
                if (t) t.localRotation = r0 * Quaternion.AngleAxis(Mathf.Sin(tm + ph) * (4f + 22f * moveAmt), Vector3.up) * Quaternion.AngleAxis(-Mathf.Max(0, Mathf.Cos(tm + ph)) * 18f * moveAmt, Vector3.right);
            foreach (var (t, r0, ph) in wiggles)
                if (t) t.localRotation = r0 * Quaternion.Euler(Mathf.Sin(Time.time * 3f + ph) * 10f, Mathf.Sin(Time.time * 2.3f + ph * 1.3f) * 9f, 0);
            if (kind == Kind.Roach && wingL && !attacking)
            {
                float f = moveAmt > 0.3f ? Mathf.Sin(Time.time * 40f) * 6f : 0;
                wingL.localRotation = wingL0 * Quaternion.Euler(0, 0, f); wingR.localRotation = wingR0 * Quaternion.Euler(0, 0, -f);
            }
            if (kind == Kind.Bat && !attacking)
            {
                float flap = Mathf.Sin(Time.time * 7f) * 38f;
                if (wingL) wingL.localRotation = wingL0 * Quaternion.Euler(0, 0, flap);
                if (wingR) wingR.localRotation = wingR0 * Quaternion.Euler(0, 0, -flap);
                visual.localPosition = Vector3.up * (0.55f + Mathf.Sin(Time.time * 7f - 1f) * 0.18f);
            }
            if (kind == Kind.Toad && body && !attacking)
            {
                var th = body.Find("Throat");
                if (th) th.localScale = new Vector3(0.9f, 0.5f, 0.6f) * (1f + Mathf.Max(0, Mathf.Sin(Time.time * 2.2f)) * 0.35f);
            }
            if ((kind == Kind.Slug || kind == Kind.Mold) && moveAmt > 0.2f && Time.time > nextDrip)
            {
                nextDrip = Time.time + 0.35f;
                Fx.Splat(transform.position - transform.forward * cc.radius * 0.8f, 0.9f * scale, "slime_b");
            }
        }

        /// <summary>Eyes swell and glow right before an attack — the tell.</summary>
        IEnumerator EyeTell()
        {
            for (float k = 0; k < 1; k += Time.deltaTime / 0.35f)
            {
                float m = 1 + 0.6f * Mathf.Sin(k * Mathf.PI);
                foreach (var (t, s0) in eyes) if (t) t.localScale = s0 * m;
                yield return null;
            }
            foreach (var (t, s0) in eyes) if (t) t.localScale = s0;
        }

        /// <summary>Intro: rears up and roars when you walk in.</summary>
        IEnumerator Roar(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 2f;
            if (t) Face(t.transform.position - transform.position);
            StartCoroutine(EyeTell());
            for (float k = 0; k < 1; k += Time.deltaTime / 0.4f)
            {
                visual.localRotation = Quaternion.Euler(-22f * k, 0, 0);
                Arms(-120f * k);
                if (body) body.localScale = bodyScale0 * (1 + 0.15f * k);
                yield return null;
            }
            SewerGame.Instance.Shake(0.45f);
            Fx.Pop(transform.position + Vector3.up * (cc.height + 1f), "hit_wham", 1.8f + scale * 0.3f);
            Vector3 mouth = transform.position + Vector3.up * cc.height * 0.75f + transform.forward * cc.radius;
            for (float tm = 0; tm < 0.9f; tm += Time.deltaTime)
            {
                visual.localRotation = Quaternion.Euler(-22f, Mathf.Sin(tm * 45f) * 5f, 0);
                if (Time.frameCount % 3 == 0) Fx.Burst(mouth, new Color(1f, 1f, 1f, 0.6f), 3, 7f, 0.5f, 0.4f, 0f, "fx_soft", false, null, 0.3f);
                if (kind == Kind.Bat) { if (wingL) wingL.localRotation = wingL0 * Quaternion.Euler(0, 0, 50f); if (wingR) wingR.localRotation = wingR0 * Quaternion.Euler(0, 0, -50f); }
                yield return null;
            }
            for (float k = 0; k < 1; k += Time.deltaTime / 0.3f)
            {
                visual.localRotation = Quaternion.Slerp(Quaternion.Euler(-22f, 0, 0), Quaternion.identity, k);
                Arms(Mathf.Lerp(-120f, 0, k));
                yield return null;
            }
            if (body) body.localScale = bodyScale0;
            attacking = false;
        }

        // ================================================================ boss attacks (each has its own readable wind-up, no red circles)
        // 0 slam, 1 bite-charge, 2 jump, 3 spit, 4 slime wave, 5 summon, 6 burrow, 7 spores, 8 claw spin, 9 rock throw
        static readonly System.Collections.Generic.Dictionary<Kind, int[]> Sets = new()
        {
            { Kind.Slug,  new[] { 0, 2, 4 } },
            { Kind.Rat,   new[] { 1, 5, 0 } },
            { Kind.Worm,  new[] { 6, 3, 1 } },
            { Kind.Mold,  new[] { 7, 3, 2 } },
            { Kind.Crab,  new[] { 1, 8, 0 } },
            { Kind.Troll, new[] { 9, 0, 1 } },
            { Kind.King,  new[] { 0, 1, 2, 3, 4, 5, 9, 12 } },
            { Kind.Toad,  new[] { 10, 2, 3 } },
            { Kind.Roach, new[] { 11, 5, 1 } },
            { Kind.Octo,  new[] { 12, 13, 0 } },
            { Kind.Spider,new[] { 14, 2, 1 } },
            { Kind.Bat,   new[] { 16, 15, 3 } },
        };
        float nextSummon;
        readonly System.Collections.Generic.List<Enemy> minions = new();

        bool Usable(int a, float dist)
        {
            switch (a)
            {
                case 0: return dist < slamR * 1.1f;
                case 1: return dist > 2f && dist < 10f;
                case 2: return dist > 3f && dist < 15f;
                case 3: case 7: case 9: return dist > 4f && dist < 20f;
                case 4: return dist < 12f;
                case 5: minions.RemoveAll(m => m == null || m.Hp.Dead); return Time.time > nextSummon && minions.Count < 3;
                case 6: return dist > 4f && dist < 18f;
                case 8: return dist < 9f;
                case 10: return dist > 3f && dist < 11f;
                case 11: return dist > 3f && dist < 14f;
                case 12: return dist < 16f;
                case 13: case 14: return dist > 4f && dist < 17f;
                case 15: return dist < 10f;
                case 16: return dist > 3f && dist < 18f;
            }
            return false;
        }

        void ChooseAttack(Player t, float dist)
        {
            var set = Sets[kind];
            var ok = new System.Collections.Generic.List<int>();
            foreach (int a in set) if (Usable(a, dist)) ok.Add(a);
            if (ok.Count == 0) return;
            int pick = ok[Random.Range(0, ok.Count)];
            if (pick == lastAttack && ok.Count > 1 && Random.value < 0.7f) pick = ok[(ok.IndexOf(pick) + 1) % ok.Count];
            lastAttack = pick;
            StartCoroutine(EyeTell());
            switch (pick)
            {
                case 0: StartCoroutine(SlamAttack()); break;
                case 1: StartCoroutine(BiteCharge(t)); break;
                case 2: StartCoroutine(JumpSlam(t)); break;
                case 3: StartCoroutine(SpitVolley(t)); break;
                case 4: StartCoroutine(SlimeWave()); break;
                case 5: StartCoroutine(Summon()); break;
                case 6: StartCoroutine(Burrow(t)); break;
                case 7: StartCoroutine(Spores(t)); break;
                case 8: StartCoroutine(ClawSpin(t)); break;
                case 9: StartCoroutine(RockThrow(t)); break;
                case 10: StartCoroutine(TongueLash(t)); break;
                case 11: StartCoroutine(Skitter(t)); break;
                case 12: StartCoroutine(Tentacles(t)); break;
                case 13: StartCoroutine(InkSquirt(t)); break;
                case 14: StartCoroutine(WebShot(t)); break;
                case 15: StartCoroutine(Screech(t)); break;
                default: StartCoroutine(Swoop(t)); break;
            }
        }

        Color SkinColor()
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials)
                    if (m && m.HasProperty("_BaseColor") && (m.name.StartsWith("Skin") || r.name == "Shell" || r.name == "Head")) return m.GetColor("_BaseColor");
            return Mat.Hex("#7CFF3A");
        }

        /// <summary>Rears up tall, slams down: a ring of goo rolls outward — jump over it.</summary>
        IEnumerator SlimeWave()
        {
            attacking = true;
            nextAttack = Time.time + 2.6f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.55f)
            {
                if (Stunned) { attacking = false; yield break; }
                if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1 - 0.12f * k, 1 + 0.3f * k, 1 - 0.12f * k));
                visual.localPosition = Vector3.up * 0.3f * k;
                Arms(-140f * k);
                yield return null;
            }
            if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1.3f, 0.7f, 1.3f));
            visual.localPosition = Vector3.zero; Arms(30f);
            SewerGame.Instance.Shake(0.3f);
            Color goo = Color.Lerp(SkinColor(), Mat.Hex("#7CFF3A"), 0.5f);
            var gm = Mat.Get(goo, 0.6f, goo * 0.4f);
            const int n = 28;
            var blobs = new Transform[n];
            for (int k = 0; k < n; k++) blobs[k] = Geo.Prim(PrimitiveType.Sphere, null, "WaveBlob", transform.position, new Vector3(0.9f, 0.55f, 0.9f), gm).transform;
            Vector3 c0 = transform.position; bool hit = false;
            StartCoroutine(Relax(0.4f));
            for (float r = cc.radius + 0.5f; r < 13f; r += 7.5f * Time.deltaTime)
            {
                for (int k = 0; k < n; k++)
                {
                    float a = k * Mathf.PI * 2 / n;
                    blobs[k].position = c0 + new Vector3(Mathf.Cos(a) * r, 0.2f + Mathf.Abs(Mathf.Sin(Time.time * 12f + k)) * 0.15f, Mathf.Sin(a) * r);
                }
                var p = SewerGame.Instance.Player;
                if (!hit && p && !p.Hp.Dead)
                {
                    Vector3 d = p.transform.position - c0; float h = d.y; d.y = 0;
                    if (Mathf.Abs(d.magnitude - r) < 0.7f && h < 0.55f)
                    {
                        hit = true; p.Hp.Hit(slamDmg * 0.7f); p.Knock(d.normalized * 9f);
                        Fx.Burst(p.transform.position + Vector3.up * 0.5f, goo, 10, 4f, 0.3f, 0.5f, 1.5f, "fx_blob", false);
                    }
                }
                yield return null;
            }
            foreach (var b in blobs) if (b) Object.Destroy(b.gameObject);
            attacking = false;
        }

        IEnumerator Relax(float time)
        {
            for (float k = 0; k < 1; k += Time.deltaTime / time)
            {
                if (body) body.localScale = Vector3.Lerp(body.localScale, bodyScale0, k);
                yield return null;
            }
        }

        /// <summary>Squeals with arms up — sewer crawlers pop out of the floor around it.</summary>
        IEnumerator Summon()
        {
            attacking = true;
            nextAttack = Time.time + 2.2f;
            nextSummon = Time.time + 14f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.7f)
            {
                if (Stunned) { attacking = false; yield break; }
                Arms(-160f * Mathf.Sin(k * Mathf.PI * 3f) * 0.5f - 80f);
                visual.localRotation = Quaternion.Euler(-15f, Mathf.Sin(k * 40f) * 8f, 0);
                yield return null;
            }
            Fx.Pop(transform.position + Vector3.up * (cc.height + 0.5f), "hit_pow", 1.6f);
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = transform.position + Quaternion.Euler(0, k * 120f + Random.Range(-20f, 20f), 0) * transform.forward * (cc.radius + 2.2f) + Vector3.up * 0.3f;
                if (Room != null) { Vector3 off = p - Room.Center; off.y = 0; if (off.magnitude > Room.Size * 0.4f) p = Room.Center + off.normalized * Room.Size * 0.4f + Vector3.up * (p.y - Room.Center.y); }
                Fx.Burst(p, new Color(0.55f, 0.45f, 0.35f, 0.9f), 16, 4f, 0.5f, 0.6f, 0.4f, "fx_soft");
                var c = Crawler.Spawn(p, new Vector2(p.x, p.z).magnitude, Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg, transform.parent);
                minions.Add(c);
                yield return new WaitForSeconds(0.15f);
            }
            visual.localRotation = Quaternion.identity;
            yield return new WaitForSeconds(0.3f);
            attacking = false;
        }

        /// <summary>Dives into the floor, a dirt trail rushes toward you, then it bursts out underneath.</summary>
        IEnumerator Burrow(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 3f;
            float h = cc.height;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.5f)
            {
                visual.localPosition = Vector3.down * h * 1.3f * k * k;
                visual.localRotation = Quaternion.Euler(60f * k, 0, 0);
                if (Random.value < 0.4f) Fx.Burst(transform.position + Vector3.up * 0.2f, new Color(0.45f, 0.38f, 0.3f, 0.9f), 4, 3f, 0.5f, 0.5f, 1f, "fx_soft");
                yield return null;
            }
            cc.enabled = false;
            Vector3 target = t ? t.transform.position : transform.position;
            for (float time = 0; time < 1.3f; time += Time.deltaTime)
            {
                if (t && time < 0.9f) target = t.transform.position;
                Vector3 to = target - transform.position; to.y = 0;
                if (Room != null) { Vector3 off = target - Room.Center; off.y = 0; if (off.magnitude > Room.Size * 0.4f) { target = Room.Center + off.normalized * Room.Size * 0.4f; target.y = transform.position.y; } }
                transform.position += Vector3.ClampMagnitude(to, 10f * Time.deltaTime);
                if (Time.frameCount % 3 == 0) Fx.Burst(transform.position + Vector3.up * 0.15f, new Color(0.45f, 0.38f, 0.3f, 0.9f), 3, 2f, 0.6f, 0.6f, 0.5f, "fx_soft");
                yield return null;
            }
            // rumble, then burst out
            for (float k = 0; k < 0.45f; k += Time.deltaTime)
            {
                if (Time.frameCount % 2 == 0) Fx.Burst(transform.position + Random.insideUnitSphere * 1.2f + Vector3.up * 0.1f, new Color(0.5f, 0.42f, 0.33f, 0.9f), 2, 3f, 0.4f, 0.4f, 1f, "fx_soft");
                yield return null;
            }
            SewerGame.Instance.Shake(0.4f);
            Fx.Pop(transform.position + Vector3.up * h, "hit_wham", 1.6f * scale);
            DustRing(transform.position, 3f);
            HurtIfNear(transform.position, 2.6f, slamDmg, 12f);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.25f)
            {
                visual.localPosition = Vector3.Lerp(Vector3.down * h * 1.3f, Vector3.up * 0.6f, k);
                visual.localRotation = Quaternion.Euler(Mathf.Lerp(60f, -25f, k), 0, 0);
                yield return null;
            }
            for (float k = 0; k < 1; k += Time.deltaTime / 0.3f)
            {
                visual.localPosition = Vector3.Lerp(Vector3.up * 0.6f, Vector3.zero, k);
                visual.localRotation = Quaternion.Slerp(Quaternion.Euler(-25f, 0, 0), Quaternion.identity, k);
                yield return null;
            }
            cc.enabled = true;
            attacking = false;
        }

        /// <summary>Swells up and bursts three poison spore clouds around you.</summary>
        IEnumerator Spores(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 3f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.6f)
            {
                if (Stunned) { attacking = false; yield break; }
                if (body) body.localScale = bodyScale0 * (1 + 0.25f * k + Mathf.Sin(k * 50f) * 0.02f);
                yield return null;
            }
            if (body) body.localScale = bodyScale0 * 0.9f;
            Fx.Burst(transform.position + Vector3.up * cc.height * 0.8f, Mat.Hex("#C9F04A"), 30, 6f, 0.6f, 0.8f, -0.1f, "fx_soft", false, Mat.Hex("#B46BFF"), 0.6f);
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = (t ? t.transform.position : transform.position + transform.forward * 5f) + (k == 0 ? Vector3.zero : Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward * Random.Range(2.5f, 4f));
                if (Room != null) { Vector3 off = p - Room.Center; off.y = 0; if (off.magnitude > Room.Size * 0.42f) p = Room.Center + off.normalized * Room.Size * 0.42f + Vector3.up * (p.y - Room.Center.y); }
                SporeCloud.Create(p, 2.3f, 4.5f, 6f);
                yield return new WaitForSeconds(0.12f);
            }
            StartCoroutine(Relax(0.4f));
            yield return new WaitForSeconds(0.4f);
            attacking = false;
        }

        /// <summary>Crouches with claws out, then spins like a top across the room and gets dizzy.</summary>
        IEnumerator ClawSpin(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 3.2f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.5f)
            {
                if (Stunned) { attacking = false; yield break; }
                Arms(-80f * k);
                if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1 + 0.1f * k, 1 - 0.15f * k, 1 + 0.1f * k));
                visual.localRotation = Quaternion.Euler(0, -40f * k, 0);
                yield return null;
            }
            float nextHit = 0, spin = 0;
            for (float time = 0; time < 1.7f && !Stunned && !Hp.Dead; time += Time.deltaTime)
            {
                spin += 1100f * Time.deltaTime;
                visual.localRotation = Quaternion.Euler(0, spin, 0);
                Arms(-80f);
                Vector3 to = t ? t.transform.position - transform.position : transform.forward; to.y = 0;
                if (cc.enabled) cc.Move(to.normalized * 6.5f * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);
                if (Room != null && (transform.position - Room.Center).magnitude > Room.Size * 0.45f && cc.enabled) cc.Move((Room.Center - transform.position).normalized * 7f * Time.deltaTime);
                if (Time.frameCount % 4 == 0) Fx.Burst(transform.position + Vector3.up * 0.6f, Color.white, 3, 5f, 0.2f, 0.2f, 0f, "fx_star", true, Mat.Hex("#FFB347"));
                var p = SewerGame.Instance.Player;
                if (p && !p.Hp.Dead && time > nextHit && (p.transform.position - transform.position).sqrMagnitude < (cc.radius + 1.4f) * (cc.radius + 1.4f))
                {
                    nextHit = time + 0.5f;
                    p.Hp.Hit(slamDmg * 0.55f);
                    Vector3 d = p.transform.position - transform.position; d.y = 0;
                    p.Knock(d.normalized * 12f);
                    Fx.Pop(p.transform.position + Vector3.up * 1.7f, "hit_pow", 1.1f);
                }
                yield return null;
            }
            visual.localRotation = Quaternion.identity;
            Stun(0.9f);   // dizzy — a chance to hit back
            StartCoroutine(Relax(0.3f));
            yield return new WaitForSeconds(0.9f);
            attacking = false;
        }

        /// <summary>Pulls a chunk of rubble out of the floor, lifts it overhead and hurls it at you.</summary>
        IEnumerator RockThrow(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 2.6f;
            var rock = Geo.Prim(PrimitiveType.Sphere, transform, "HeldRock", new Vector3(0, 0.3f, cc.radius + 0.4f), Vector3.one * (0.9f + scale * 0.25f), Mat.Get(Mat.Hex("#6E6A66"), 0.15f));
            warn = rock;
            Fx.Burst(transform.position + transform.forward * (cc.radius + 0.4f), new Color(0.5f, 0.45f, 0.4f, 0.9f), 12, 3f, 0.5f, 0.5f, 0.5f, "fx_soft");
            for (float k = 0; k < 1; k += Time.deltaTime / 0.7f)
            {
                if (Stunned) { Object.Destroy(rock); attacking = false; yield break; }
                if (t) Face(t.transform.position - transform.position);
                rock.transform.localPosition = Vector3.Lerp(new Vector3(0, 0.3f, cc.radius + 0.4f), new Vector3(0, cc.height + 0.6f, -0.2f), Mathf.SmoothStep(0, 1, k));
                Arms(-170f * k);
                visual.localRotation = Quaternion.Euler(-15f * k, 0, 0);
                yield return null;
            }
            Vector3 from = rock.transform.position, to = t ? t.transform.position : transform.position + transform.forward * 8f;
            Object.Destroy(rock);
            GooShot.Launch(from, to, Mat.Hex("#6E6A66"), slamDmg * 0.9f, 0.85f, 0.9f + scale * 0.25f, true);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.15f)
            {
                Arms(Mathf.Lerp(-170f, 40f, k));
                visual.localRotation = Quaternion.Euler(Mathf.Lerp(-15f, 15f, k), 0, 0);
                yield return null;
            }
            yield return new WaitForSeconds(0.3f);
            visual.localRotation = Quaternion.identity;
            attacking = false;
        }

        IEnumerator After(float d, System.Action a) { yield return new WaitForSeconds(d); a(); }
        Vector3 InRoom(Vector3 p, float frac = 0.42f)
        {
            if (Room == null) return p;
            Vector3 off = p - Room.Center; off.y = 0;
            if (off.magnitude > Room.Size * frac) p = Room.Center + off.normalized * Room.Size * frac + Vector3.up * (p.y - Room.Center.y);
            return p;
        }
        void KeepInRoom()
        {
            if (Room == null || !cc.enabled) return;
            Vector3 off = transform.position - Room.Center; off.y = 0;
            float lim = Room.Size * 0.45f;
            if (off.magnitude > lim) cc.Move(-off.normalized * (off.magnitude - lim));
        }
        void SetTongue(float len)
        {
            tongueMesh.localPosition = new Vector3(0, 0, len * 0.5f);
            tongueMesh.localScale = new Vector3(0.24f, 0.08f, Mathf.Max(0.01f, len));
            tongueTip.localPosition = new Vector3(0, 0, len);
        }

        /// <summary>Toad: throat puffs, the sticky tongue shoots out, grabs you and yanks you in for a chomp.</summary>
        IEnumerator TongueLash(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 2.4f;
            var throat = body ? body.Find("Throat") : null;
            Vector3 th0 = throat ? throat.localScale : Vector3.one;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.6f)
            {
                if (Stunned) { if (throat) throat.localScale = th0; attacking = false; yield break; }
                if (t) Face(t.transform.position - transform.position);
                if (throat) throat.localScale = th0 * (1 + 0.7f * Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3)));
                if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1 + 0.08f * k, 1 - 0.12f * k, 1 + 0.08f * k));
                yield return null;
            }
            if (throat) throat.localScale = th0;
            if (!tongue) { attacking = false; yield break; }
            tongue.gameObject.SetActive(true);
            Vector3 aim = t ? t.transform.position + Vector3.up * 0.9f : tongue.position + transform.forward * 8f;
            Vector3 dir = aim - tongue.position;
            float L = Mathf.Min(dir.magnitude + 0.8f, 11f); dir.Normalize();
            tongue.rotation = Quaternion.LookRotation(dir);
            float unit = Mathf.Max(0.01f, tongue.lossyScale.z);
            bool caught = false;
            var p = SewerGame.Instance.Player;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.13f)
            {
                float len = L * k; SetTongue(len / unit);
                Vector3 tip = tongue.position + dir * len;
                if (!caught && p && !p.Hp.Dead && (p.transform.position + Vector3.up * 0.9f - tip).magnitude < 1.1f)
                {
                    caught = true; p.Hp.Hit(slamDmg * 0.5f); Fx.Pop(tip, "hit_pow", 1.2f);
                    Fx.Burst(tip, Mat.Hex("#FF5C93"), 10, 4f, 0.35f, 0.4f, 1f, "fx_blob");
                }
                yield return null;
            }
            if (body) body.localScale = bodyScale0;
            if (caught && p) p.Knock(-dir * 17f);   // yank!
            for (float k = 0; k < 1; k += Time.deltaTime / 0.28f)
            {
                SetTongue(L * (1 - k) / unit);
                yield return null;
            }
            tongue.gameObject.SetActive(false);
            if (caught)
            {
                for (float k = 0; k < 1; k += Time.deltaTime / 0.12f) { visual.localRotation = Quaternion.Euler(-15f * k, 0, 0); yield return null; }
                Fx.Pop(transform.position + transform.forward * cc.radius + Vector3.up * cc.height * 0.6f, "hit_wham", 1.4f);
                HurtIfNear(transform.position + transform.forward * cc.radius, 2.6f, slamDmg * 0.5f, 13f);
                for (float k = 0; k < 1; k += Time.deltaTime / 0.2f) { visual.localRotation = Quaternion.Euler(-15f * (1 - k), 0, 0); yield return null; }
            }
            visual.localRotation = Quaternion.identity;
            yield return new WaitForSeconds(0.3f);
            attacking = false;
        }

        /// <summary>Roach: antennae twitch, then three lightning zig-zag dashes ending in a bite.</summary>
        IEnumerator Skitter(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 2.8f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.45f)
            {
                if (Stunned) { attacking = false; yield break; }
                if (t) Face(t.transform.position - transform.position);
                visual.localRotation = Quaternion.Euler(-10f * k, Mathf.Sin(k * 60f) * 6f, 0);
                Arms(-40f * Mathf.Abs(Mathf.Sin(k * 30f)));
                yield return null;
            }
            for (int n = 0; n < 3 && t && !Stunned && !Hp.Dead; n++)
            {
                Vector3 to = t.transform.position - transform.position; to.y = 0;
                Vector3 side = Vector3.Cross(Vector3.up, to.normalized) * (n % 2 == 0 ? 1 : -1);
                Vector3 dir = n == 2 ? to.normalized : (to.normalized + side * 0.8f).normalized;
                Face(dir); bool hit = false;
                visual.localRotation = Quaternion.Euler(8f, 0, 0);
                for (float tm = 0; tm < 0.26f; tm += Time.deltaTime)
                {
                    if (cc.enabled) cc.Move(dir * 18f * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);
                    KeepInRoom();
                    if (wingL) { float f = Mathf.Sin(Time.time * 60f) * 25f; wingL.localRotation = wingL0 * Quaternion.Euler(0, 0, 20f + f); wingR.localRotation = wingR0 * Quaternion.Euler(0, 0, -20f - f); }
                    if (Time.frameCount % 2 == 0) Fx.Burst(transform.position + Vector3.up * 0.1f, new Color(0.5f, 0.45f, 0.4f, 0.8f), 2, 2f, 0.4f, 0.4f, 0.5f, "fx_soft");
                    var p = SewerGame.Instance.Player;
                    if (!hit && p && !p.Hp.Dead && (p.transform.position - transform.position).sqrMagnitude < (cc.radius + 1.3f) * (cc.radius + 1.3f))
                    {
                        hit = true; Arms(-60f);
                        p.Hp.Hit(slamDmg * 0.45f); p.Knock(dir * 9f);
                        Fx.Pop(p.transform.position + Vector3.up * 1.6f, "hit_pow", 1.1f);
                    }
                    yield return null;
                }
                Arms(0);
                yield return new WaitForSeconds(0.12f);
            }
            if (wingL) { wingL.localRotation = wingL0; wingR.localRotation = wingR0; }
            visual.localRotation = Quaternion.identity;
            yield return new WaitForSeconds(0.25f);
            attacking = false;
        }

        /// <summary>Octopus: plunges its arms into the floor — tentacles burst up wherever you stand (bubbles warn first).</summary>
        IEnumerator Tentacles(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 3.4f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.5f)
            {
                if (Stunned) { attacking = false; yield break; }
                Arms(70f * k);
                if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1 + 0.1f * k, 1 - 0.15f * k, 1 + 0.1f * k));
                yield return null;
            }
            SewerGame.Instance.Shake(0.15f);
            int n = kind == Kind.King ? 5 : 4;
            for (int i = 0; i < n; i++)
            {
                var p = SewerGame.Instance.Player;
                Vector3 at = p ? p.transform.position + Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * 0.8f : transform.position + transform.forward * 5f;
                at = InRoom(at); at.y = transform.position.y;
                StartCoroutine(TentacleBurst(at));
                yield return new WaitForSeconds(0.45f);
            }
            yield return new WaitForSeconds(0.7f);
            Arms(0); StartCoroutine(Relax(0.3f));
            attacking = false;
        }

        IEnumerator TentacleBurst(Vector3 at)
        {
            Color col = SkinColor();
            for (float tm = 0; tm < 0.65f; tm += Time.deltaTime)
            {
                if (Time.frameCount % 3 == 0) Fx.Burst(at + Vector3.up * 0.1f + Random.insideUnitSphere * 0.4f, Color.Lerp(col, Color.white, 0.3f), 3, 2.5f, 0.3f, 0.4f, 1f, "fx_blob");
                yield return null;
            }
            var root = new GameObject("Tentacle").transform;
            root.position = at; root.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
            var skin = Mat.Get(col, 0.6f); var suck = Mat.Get(Color.Lerp(col, Color.white, 0.5f), 0.5f);
            var segs = new Transform[6];
            for (int j = 0; j < segs.Length; j++)
            {
                segs[j] = Geo.Prim(PrimitiveType.Sphere, root, "Seg", new Vector3(0, j * 0.5f, 0), Vector3.one * (0.8f - j * 0.11f), skin).transform;
                Geo.Prim(PrimitiveType.Sphere, segs[j], "Sucker", new Vector3(0, 0, 0.45f), new Vector3(0.4f, 0.4f, 0.15f), suck);
            }
            float sz = 0.8f + scale * 0.2f;
            Fx.Pop(at + Vector3.up * 1.6f, "hit_wham", 1.1f);
            DustRing(at, 1.6f);
            bool hit = false;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.16f)
            {
                root.localScale = Vector3.one * sz * Mathf.Lerp(0.3f, 1f, k);
                root.position = at + Vector3.down * (1 - k) * 2.5f;
                var p = SewerGame.Instance.Player;
                if (!hit && k > 0.3f && p && !p.Hp.Dead)
                {
                    Vector3 d = p.transform.position - at; float dy = d.y; d.y = 0;
                    if (d.magnitude < 1.4f && dy > -0.5f && dy < 2.5f) { hit = true; p.Hp.Hit(slamDmg * 0.6f); p.Knock((d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward) * 10f); }
                }
                yield return null;
            }
            for (float tm = 0; tm < 0.8f; tm += Time.deltaTime)
            {
                for (int j = 1; j < segs.Length; j++) segs[j].localPosition = new Vector3(Mathf.Sin(Time.time * 6f + j) * 0.13f * j, j * 0.5f, Mathf.Cos(Time.time * 5f + j) * 0.08f * j);
                yield return null;
            }
            for (float k = 0; k < 1; k += Time.deltaTime / 0.3f) { root.position = at + Vector3.down * k * 3f * sz; yield return null; }
            Object.Destroy(root.gameObject);
        }

        /// <summary>Octopus: puffs up and squirts ink blobs — they leave dark clouds that slow and sting.</summary>
        IEnumerator InkSquirt(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 3f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.5f)
            {
                if (Stunned) { attacking = false; yield break; }
                if (t) Face(t.transform.position - transform.position);
                if (body) body.localScale = bodyScale0 * (1 + 0.2f * k + Mathf.Sin(k * 60f) * 0.02f);
                yield return null;
            }
            Color ink = Mat.Hex("#1B1030"), inkB = Mat.Hex("#4A2A6A");
            Vector3 from = transform.position + Vector3.up * cc.height * 0.55f + transform.forward * cc.radius;
            for (int i = 0; i < 3; i++)
            {
                Vector3 to = (t ? t.transform.position : transform.position + transform.forward * 6f) + (i == 0 ? Vector3.zero : Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward * Random.Range(2.5f, 3.5f));
                to = InRoom(to); to.y = transform.position.y;
                GooShot.Launch(from, to, ink, slamDmg * 0.35f, 0.6f, 0.65f);
                Vector3 land = to;
                StartCoroutine(After(0.6f, () => SporeCloud.Create(land, 2.6f, 5f, 2.5f, ink, inkB, true)));
                if (body) body.localScale = bodyScale0 * 0.9f;
                Fx.Burst(from, ink, 8, 4f, 0.4f, 0.4f, 0.5f, "fx_blob");
                yield return new WaitForSeconds(0.08f);
                if (body) body.localScale = bodyScale0 * 1.1f;
                yield return new WaitForSeconds(0.12f);
            }
            StartCoroutine(Relax(0.35f));
            yield return new WaitForSeconds(0.35f);
            attacking = false;
        }

        /// <summary>Spider: rears up and shoots three sticky web balls — webs on the floor slow you down.</summary>
        IEnumerator WebShot(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 2.8f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.55f)
            {
                if (Stunned) { visual.localRotation = Quaternion.identity; attacking = false; yield break; }
                if (t) Face(t.transform.position - transform.position);
                visual.localRotation = Quaternion.Euler(-28f * k, 0, 0);
                Arms(-50f * k);
                yield return null;
            }
            Color web = Mat.Hex("#F2F2F2");
            Vector3 from = transform.position + Vector3.up * cc.height * 0.8f + transform.forward * cc.radius;
            for (int i = 0; i < 3; i++)
            {
                Vector3 to = t ? t.transform.position : transform.position + transform.forward * 7f;
                if (i > 0) to += Vector3.Cross(Vector3.up, transform.forward) * (i == 1 ? -2.8f : 2.8f);
                to = InRoom(to); to.y = transform.position.y;
                GooShot.Launch(from, to, web, slamDmg * 0.3f, 0.5f, 0.5f);
                Vector3 land = to;
                StartCoroutine(After(0.5f, () => SporeCloud.Create(land, 1.9f, 6f, 0f, web, Mat.Hex("#CFCFE0"), true)));
                Arms(-50f + (i % 2) * 30f);
                yield return new WaitForSeconds(0.13f);
            }
            for (float k = 0; k < 1; k += Time.deltaTime / 0.3f)
            {
                visual.localRotation = Quaternion.Slerp(Quaternion.Euler(-28f, 0, 0), Quaternion.identity, k);
                Arms(Mathf.Lerp(-50f, 0, k));
                yield return null;
            }
            attacking = false;
        }

        /// <summary>Bat: wraps its wings, then screeches — rings of sound fly out in a cone and blast you back.</summary>
        IEnumerator Screech(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 2.6f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.5f)
            {
                if (Stunned) { attacking = false; yield break; }
                if (t) Face(t.transform.position - transform.position);
                Arms(-70f * k);
                if (body) body.localScale = bodyScale0 * (1 - 0.12f * k);
                yield return null;
            }
            SewerGame.Instance.Shake(0.25f);
            Fx.Pop(transform.position + Vector3.up * (cc.height + 1.2f), "hit_pow", 1.6f);
            Vector3 o = transform.position + Vector3.up * cc.height * 0.8f + transform.forward * cc.radius, fwd = transform.forward;
            var ringM = Mat.Get(Mat.Hex("#E0B3FF"), 0.9f, Mat.Hex("#B46BFF") * 1.2f);
            var rings = new List<(Transform t, float born)>();
            bool hit = false; float nextRing = 0;
            for (float tm = 0; tm < 0.9f; tm += Time.deltaTime)
            {
                Arms(45f + Mathf.Sin(tm * 60f) * 10f);
                if (body) body.localScale = bodyScale0 * (1.12f + Mathf.Sin(tm * 70f) * 0.04f);
                if (tm > nextRing)
                {
                    nextRing = tm + 0.11f;
                    var r = new GameObject("SoundRing").transform; r.position = o; r.rotation = Quaternion.LookRotation(fwd);
                    for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6f; Geo.Prim(PrimitiveType.Sphere, r, "Dot", new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.7f, Vector3.one * 0.16f, ringM); }
                    rings.Add((r, Time.time));
                }
                for (int i = rings.Count - 1; i >= 0; i--)
                {
                    float age = Time.time - rings[i].born;
                    if (age > 0.75f) { Object.Destroy(rings[i].t.gameObject); rings.RemoveAt(i); continue; }
                    rings[i].t.position = o + fwd * age * 15f;
                    rings[i].t.localScale = Vector3.one * (1 + age * 4f);
                }
                var p = SewerGame.Instance.Player;
                if (!hit && tm > 0.12f && p && !p.Hp.Dead)
                {
                    Vector3 d = p.transform.position + Vector3.up - o;
                    if (d.magnitude < 11f && Vector3.Dot(d.normalized, fwd) > 0.72f)
                    { hit = true; p.Hp.Hit(slamDmg * 0.55f); p.Knock(fwd * 15f); Fx.Pop(p.transform.position + Vector3.up * 1.8f, "hit_pow", 1.1f); }
                }
                yield return null;
            }
            foreach (var r in rings) if (r.t) Object.Destroy(r.t.gameObject);
            Arms(0); StartCoroutine(Relax(0.3f));
            yield return new WaitForSeconds(0.3f);
            attacking = false;
        }

        /// <summary>Bat: flaps up to the ceiling, hunts you from above (its shadow follows you) and dive-bombs.</summary>
        IEnumerator Swoop(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 3.4f;
            Vector3 v0 = visual.localPosition, high = Vector3.up * 6f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.6f)
            {
                if (Stunned) { attacking = false; yield break; }
                visual.localPosition = Vector3.Lerp(v0, high, Mathf.SmoothStep(0, 1, k));
                float f = Mathf.Sin(k * 45f) * 55f;
                if (wingL) wingL.localRotation = wingL0 * Quaternion.Euler(0, 0, f);
                if (wingR) wingR.localRotation = wingR0 * Quaternion.Euler(0, 0, -f);
                if (Time.frameCount % 4 == 0) Fx.Burst(transform.position + Vector3.up * 0.1f, new Color(0.6f, 0.55f, 0.5f, 0.7f), 3, 3f, 0.5f, 0.5f, 0f, "fx_soft");
                yield return null;
            }
            cc.enabled = false;
            var shadow = Geo.Prim(PrimitiveType.Cylinder, null, "BatShadow", transform.position + Vector3.up * 0.04f, new Vector3(1f, 0.01f, 1f), Mat.Get(new Color(0.05f, 0.03f, 0.08f), 0.1f));
            for (float tm = 0; tm < 0.8f; tm += Time.deltaTime)
            {
                if (t) { Vector3 to = t.transform.position - transform.position; to.y = 0; transform.position += Vector3.ClampMagnitude(to, 11f * Time.deltaTime); Face(to); }
                transform.position = InRoom(transform.position, 0.44f);
                shadow.transform.position = transform.position + Vector3.up * 0.04f;
                shadow.transform.localScale = new Vector3(1f + tm * 2.5f, 0.01f, 1f + tm * 2.5f) * Mathf.Max(1f, scale * 0.6f);
                float f = Mathf.Sin(tm * 30f) * 40f;
                if (wingL) wingL.localRotation = wingL0 * Quaternion.Euler(0, 0, f);
                if (wingR) wingR.localRotation = wingR0 * Quaternion.Euler(0, 0, -f);
                yield return null;
            }
            if (wingL) wingL.localRotation = wingL0 * Quaternion.Euler(0, 0, -60f);
            if (wingR) wingR.localRotation = wingR0 * Quaternion.Euler(0, 0, 60f);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.22f)
            {
                visual.localPosition = Vector3.Lerp(high, Vector3.zero, k * k);
                visual.localRotation = Quaternion.Euler(55f * k, 0, 0);
                yield return null;
            }
            Object.Destroy(shadow);
            SewerGame.Instance.Shake(0.4f);
            DustRing(transform.position, 2.6f);
            Fx.Pop(transform.position + Vector3.up * 1.2f, "hit_wham", 1.5f);
            HurtIfNear(transform.position, 2.5f, slamDmg, 12f);
            cc.enabled = true;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.45f)
            {
                visual.localRotation = Quaternion.Slerp(Quaternion.Euler(55f, 0, 0), Quaternion.identity, k);
                yield return null;
            }
            attacking = false;
        }

        void Face(Vector3 to) { to.y = 0; if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to.normalized); }

        void DustRing(Vector3 at, float radius)
        {
            Fx.Burst(at + Vector3.up * 0.2f, new Color(0.75f, 0.7f, 0.65f, 0.8f), 30, radius * 3f, 0.6f, 0.7f, -0.05f, "fx_soft", false, new Color(0.55f, 0.5f, 0.48f, 0.6f), radius * 0.4f);
            Fx.Burst(at + Vector3.up * 0.3f, Mat.Hex("#7CFF3A"), 14, radius * 2.2f, 0.3f, 0.6f, 1.6f, "fx_blob", false);
        }

        void HurtIfNear(Vector3 at, float radius, float dmg, float push)
        {
            var p = SewerGame.Instance.Player;
            if (!p || p.Hp.Dead) return;
            Vector3 d = p.transform.position - at;
            if (Mathf.Abs(d.y) < 2f && new Vector3(d.x, 0, d.z).magnitude < radius)
            {
                p.Hp.Hit(dmg);
                p.Knock(new Vector3(d.x, 0, d.z).normalized * push);
            }
        }

        /// <summary>Arms up, body swells and shakes, then smashes the ground.</summary>
        IEnumerator SlamAttack()
        {
            attacking = true;
            nextAttack = Time.time + 2.0f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.75f)
            {
                if (Stunned) break;
                visual.localPosition = Vector3.up * Mathf.Sin(k * Mathf.PI * 0.5f) * 0.6f + Random.insideUnitSphere * 0.05f * k;
                visual.localRotation = Quaternion.Euler(-12f * k, 0, 0);
                if (body) body.localScale = bodyScale0 * (1 + 0.15f * k);
                Arms(-130f * k);
                yield return null;
            }
            for (float k = 0; k < 1; k += Time.deltaTime / 0.1f)
            {
                visual.localPosition = Vector3.up * 0.6f * (1 - k);
                visual.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, 15f, k), 0, 0);
                Arms(Mathf.Lerp(-130f, 40f, k));
                yield return null;
            }
            if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1.2f, 0.8f, 1.2f));
            if (!Stunned && !Hp.Dead)
            {
                DustRing(transform.position, slamR);
                Fx.Pop(transform.position + Vector3.up * cc.height, "hit_wham", 1.6f * scale);
                SewerGame.Instance.Shake(0.3f);
                HurtIfNear(transform.position, slamR, slamDmg, 11f);
            }
            yield return new WaitForSeconds(0.25f);
            visual.localRotation = Quaternion.identity; visual.localPosition = Vector3.zero;
            if (body) body.localScale = bodyScale0;
            yield return new WaitForSeconds(0.2f);
            attacking = false;
        }

        /// <summary>Leans back with the jaws wide open, then charges and chomps.</summary>
        IEnumerator BiteCharge(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 2.1f;
            Vector3 dir = t.transform.position - transform.position; dir.y = 0;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : transform.forward;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.55f)
            {
                if (Stunned) break;
                if (t) { Vector3 d2 = t.transform.position - transform.position; d2.y = 0; dir = Vector3.Slerp(dir, d2.normalized, 0.15f); }
                Face(dir);
                visual.localRotation = Quaternion.Euler(-22f * k, 0, Mathf.Sin(k * 50f) * 4f * k);
                visual.localPosition = -Vector3.forward * 0.5f * k;
                if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1 - 0.08f * k, 1 + 0.12f * k, 1 - 0.08f * k));
                Arms(-60f * k);
                yield return null;
            }
            bool hit = false;
            float dist = 0, maxDist = 8f;
            while (dist < maxDist && !Stunned && !Hp.Dead)
            {
                float stepD = 22f * Time.deltaTime;
                cc.Move(dir * stepD + Vector3.down * 2f * Time.deltaTime);
                dist += stepD;
                visual.localRotation = Quaternion.Euler(18f, 0, 0);
                visual.localPosition = Vector3.forward * 0.4f;
                if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(0.9f, 0.95f, 1.25f));   // stretched lunge
                Arms(50f);
                if (Time.frameCount % 3 == 0) Fx.Ghost(transform, new Color(1f, 0.5f, 0.4f), 0.2f);
                var p = SewerGame.Instance.Player;
                if (!hit && p && !p.Hp.Dead && (p.transform.position - (transform.position + dir * cc.radius)).sqrMagnitude < (cc.radius + 1.1f) * (cc.radius + 1.1f))
                {
                    hit = true;
                    p.Hp.Hit(slamDmg * 0.9f);
                    p.Knock(dir * 13f + Vector3.up);
                    Fx.Pop(p.transform.position + Vector3.up * 1.8f, "hit_bam", 1.3f);
                    SewerGame.Instance.Shake(0.2f);
                    break;
                }
                if (Room != null && (transform.position - Room.Center).magnitude > Room.Size * 0.45f) break;
                yield return null;
            }
            for (float k = 0; k < 1; k += Time.deltaTime / 0.35f)
            {
                visual.localRotation = Quaternion.Slerp(Quaternion.Euler(18f, 0, 0), Quaternion.identity, k);
                visual.localPosition = Vector3.Lerp(Vector3.forward * 0.4f, Vector3.zero, k);
                if (body) body.localScale = Vector3.Lerp(Vector3.Scale(bodyScale0, new Vector3(0.9f, 0.95f, 1.25f)), bodyScale0, k);
                yield return null;
            }
            attacking = false;
        }

        /// <summary>Crouches, leaps high toward you (its shadow shows where it lands), belly-flops.</summary>
        IEnumerator JumpSlam(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 2.6f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.4f)
            {
                if (Stunned) { attacking = false; yield break; }
                if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1 + 0.25f * k, 1 - 0.3f * k, 1 + 0.25f * k));
                Arms(-40f * k);
                yield return null;
            }
            Vector3 a = transform.position;
            Vector3 land = t ? t.transform.position : a + transform.forward * 5f; land.y = a.y;
            if (Room != null)
            {
                Vector3 off = land - Room.Center; off.y = 0;
                if (off.magnitude > Room.Size * 0.4f) land = Room.Center + off.normalized * Room.Size * 0.4f;
                land.y = a.y;
            }
            Face(land - a);
            var shadow = Geo.Prim(PrimitiveType.Cylinder, null, "BossShadow", land + Vector3.up * 0.04f, new Vector3(0.2f, 0.01f, 0.2f), Mat.Get(new Color(0.05f, 0.03f, 0.08f), 0.1f));
            warn = shadow;
            cc.enabled = false;
            float height = 3.5f + scale;
            const float air = 0.85f;
            for (float k = 0; k < 1; k += Time.deltaTime / air)
            {
                transform.position = Vector3.Lerp(a, land, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * height;
                if (body) body.localScale = Vector3.Scale(bodyScale0, k < 0.5f ? new Vector3(0.9f, 1.15f, 0.9f) : new Vector3(1.05f, 0.95f, 1.05f));
                visual.localRotation = Quaternion.Euler(Mathf.Lerp(-15f, 25f, k), 0, 0);
                Arms(Mathf.Lerp(-150f, 30f, k));
                float sr = slamR * 2f * Mathf.Clamp01(k * 1.2f);
                shadow.transform.localScale = new Vector3(sr, 0.01f, sr);
                yield return null;
            }
            transform.position = land;
            cc.enabled = true;
            Object.Destroy(shadow);
            if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1.35f, 0.65f, 1.35f));   // splat
            DustRing(land, slamR * 1.1f);
            Fx.Splat(land, slamR * 1.4f, "slime_b");
            Fx.Pop(land + Vector3.up * cc.height, "hit_wham", 1.8f * scale);
            SewerGame.Instance.Shake(0.45f);
            HurtIfNear(land, slamR * 1.1f, slamDmg * 1.1f, 13f);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.4f)
            {
                if (body) body.localScale = Vector3.Lerp(Vector3.Scale(bodyScale0, new Vector3(1.35f, 0.65f, 1.35f)), bodyScale0, k);
                visual.localRotation = Quaternion.Slerp(Quaternion.Euler(25f, 0, 0), Quaternion.identity, k);
                yield return null;
            }
            attacking = false;
        }

        /// <summary>Rears up, puffs its cheeks and spits three goo balls that arc to where you stand.</summary>
        IEnumerator SpitVolley(Player t)
        {
            attacking = true;
            nextAttack = Time.time + 2.4f;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.5f)
            {
                if (Stunned) { attacking = false; yield break; }
                if (t) Face(t.transform.position - transform.position);
                visual.localRotation = Quaternion.Euler(-18f * k, 0, 0);
                if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1 + 0.18f * k, 1 + 0.05f * k, 1 + 0.18f * k));   // cheeks puff
                Arms(-35f * k);
                yield return null;
            }
            Color goo = Color.magenta;
            foreach (var r in GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials)
                    if (m && m.name.StartsWith("Skin") && m.HasProperty("_BaseColor")) { goo = Color.Lerp(m.GetColor("_BaseColor"), Mat.Hex("#7CFF3A"), 0.5f); break; }
            for (int n = 0; n < 3; n++)
            {
                if (Hp.Dead || Stunned) break;
                Vector3 mouth = transform.position + Vector3.up * cc.height * 0.7f + transform.forward * cc.radius;
                Vector3 target = t ? t.transform.position : mouth + transform.forward * 8f;
                target += Quaternion.Euler(0, (n - 1) * 16f, 0) * (transform.forward * Random.Range(-1f, 1.5f)) + transform.right * (n - 1) * 1.6f;
                GooShot.Launch(mouth, target, goo, slamDmg * 0.55f, 0.75f + 0.08f * n);
                visual.localRotation = Quaternion.Euler(14f, 0, 0);
                if (body) body.localScale = Vector3.Scale(bodyScale0, new Vector3(0.92f, 1.05f, 1.1f));
                Fx.Burst(mouth, goo, 8, 3f, 0.25f, 0.4f, 1f, "fx_blob", false);
                yield return new WaitForSeconds(0.08f);
                visual.localRotation = Quaternion.Euler(-10f, 0, 0);
                if (body) body.localScale = bodyScale0;
                yield return new WaitForSeconds(0.2f);
            }
            visual.localRotation = Quaternion.identity;
            yield return new WaitForSeconds(0.3f);
            attacking = false;
        }

        /// <summary>Wobble, spin and explode into goo + confetti.</summary>
        IEnumerator BossDeath()
        {
            enabled = false; cc.enabled = false; attacking = true;
            var b = VisualBase;
            Color col = Color.magenta;
            foreach (var r in GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials)
                    if (m && m.name.StartsWith("Skin") && m.HasProperty("_BaseColor")) { col = m.GetColor("_BaseColor"); break; }
            float h = cc.height;
            float nextPuff = 0;
            for (float t = 0; t < 1.4f; t += Time.deltaTime)
            {
                if (!visual) break;
                float k = t / 1.4f;
                visual.localPosition = Random.insideUnitSphere * 0.12f * (1 + k) + Vector3.up * k * 0.4f;
                visual.localRotation = Quaternion.Euler(Mathf.Sin(t * 30f) * 6f, 360f * k * k * 2f, Mathf.Cos(t * 27f) * 6f);
                visual.localScale = b * (1 + 0.12f * Mathf.Sin(t * 25f) * k + 0.15f * k);
                Arms(Mathf.Sin(t * 22f) * 60f);
                if (t > nextPuff)
                {
                    nextPuff = t + 0.18f;
                    Fx.Burst(transform.position + Vector3.up * h * Random.Range(0.3f, 0.9f) + Random.insideUnitSphere * h * 0.3f, Color.white, 6, 5f, 0.4f, 0.4f, 0f, "fx_star", true, col);
                }
                yield return null;
            }
            Vector3 c = transform.position + Vector3.up * h * 0.5f;
            Fx.Burst(c, col, 45, 11f, 0.7f, 1.1f, 1.4f, "fx_blob", false, Color.Lerp(col, Color.white, 0.5f), h * 0.3f);
            Fx.Burst(c, Mat.Hex("#FF4FD8"), 60, 13f, 0.35f, 2.2f, 0.6f, "fx_confetti", false, Mat.Hex("#3EF4FF"), h * 0.2f);
            Fx.Burst(c, Mat.Hex("#FFE45C"), 40, 10f, 0.3f, 2.0f, 0.5f, "fx_confetti", false, Mat.Hex("#B6FF3C"), h * 0.2f);
            Fx.Burst(c, Color.white, 20, 14f, 0.8f, 0.5f, 0f, "fx_star", true, Mat.Hex("#FFE45C"));
            SewerGame.Instance.StartCoroutine(Fx.Flash(c, Color.Lerp(col, Color.white, 0.6f), 25f, 0.4f));
            Fx.Pop(c + Vector3.up * h * 0.4f, "hit_ko", 3.2f);
            Fx.Splat(transform.position, 6f, "slime_a");
            SewerGame.Instance.Shake(0.6f);
            SewerGame.Instance.HitStop(0.12f);
            Destroy(gameObject);
        }

        void Defeated()
        {
            Hud.Message($"{Title} defeated!");
            if (SewerGame.Instance.ActiveBoss == this) SewerGame.Instance.ActiveBoss = null;
            OnDefeated?.Invoke();
            StopAllCoroutines();
            if (warn) Destroy(warn);
            visual.localPosition = Vector3.zero;
            StartCoroutine(BossDeath());
        }
    }
}
