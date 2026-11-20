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
        float radius, until, dps, nextPuff;
        public static void Create(Vector3 pos, float radius, float life, float dps)
        {
            var g = new GameObject("SporeCloud"); g.transform.position = pos;
            var c = g.AddComponent<SporeCloud>(); c.radius = radius; c.until = Time.time + life; c.dps = dps;
            Fx.Splat(pos, radius * 2.2f, "slime_b");
        }
        void Update()
        {
            if (Time.time > until) { Destroy(gameObject); return; }
            if (Time.time > nextPuff)
            {
                nextPuff = Time.time + 0.2f;
                Fx.Burst(transform.position + Random.insideUnitSphere * radius * 0.6f + Vector3.up * 0.6f, Mat.Hex("#B46BFF"), 4, 0.6f, 1.1f, 1.2f, -0.05f, "fx_soft", false, Mat.Hex("#C9F04A"), radius * 0.5f);
            }
            var p = SewerGame.Instance ? SewerGame.Instance.Player : null;
            if (p && !p.Hp.Dead)
            {
                Vector3 d = p.transform.position - transform.position;
                if (Mathf.Abs(d.y) < 2f && new Vector3(d.x, 0, d.z).magnitude < radius) p.Hp.Drain(dps * Time.deltaTime);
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
        enum Kind { Slug, Rat, Worm, Mold, Crab, Troll, King }
        Kind kind;
        Transform[] segments; Vector3[] segment0;
        static Kind KindOf(string title) =>
            title.Contains("King") ? Kind.King : title.Contains("Slug") ? Kind.Slug : title.Contains("Rat") ? Kind.Rat :
            title.Contains("Worm") ? Kind.Worm : title.Contains("Mold") ? Kind.Mold : title.Contains("Crab") ? Kind.Crab : Kind.Troll;

        bool BuildModel(float s, Color color)
        {
            kind = KindOf(Title);
            if (kind == Kind.Crab) { BuildCrab(s, color); return true; }
            if (kind == Kind.Worm) { BuildWorm(s, color); return true; }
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
            if (kind == Kind.Mold && body)   // mould caps all over its back
            {
                var cap = Mat.Get(Mat.Hex("#C9F04A"), 0.4f, Mat.Hex("#3A5A00"));
                for (int k = 0; k < 9; k++)
                {
                    var m = Geo.Prim(PrimitiveType.Sphere, visual, "Mould", Quaternion.Euler(-20f - Random.Range(0, 60f), Random.Range(110f, 250f), 0) * new Vector3(0, 0.9f, 0.75f) + Vector3.up * 0.4f, new Vector3(0.35f, 0.15f, 0.35f) * Random.Range(0.6f, 1.2f), cap);
                }
            }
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
                    var leg = Geo.Prim(PrimitiveType.Capsule, visual, "Leg", new Vector3(0.95f * sd, 0.35f, -0.35f + l * 0.35f), new Vector3(0.12f, 0.4f, 0.12f), dark);
                    leg.transform.localRotation = Quaternion.Euler(0, 0, -50f * sd);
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

        void BuildWorm(float s, Color color)
        {
            var skin = Mat.Get(color, 0.5f);
            var ring = Mat.Get(color * 0.6f, 0.4f);
            var mouth = Mat.Get(Mat.Hex("#2A0A1A"), 0.2f);
            var tooth = Mat.Get(Mat.Hex("#F4EED8"), 0.5f);
            var eye = Mat.Get(Color.white, 0.6f, new Color(1f, 0.85f, 0.2f));
            visual = new GameObject("Visual").transform; visual.SetParent(transform, false); visual.localScale = Vector3.one * s;
            const int n = 7;
            segments = new Transform[n]; segment0 = new Vector3[n];
            for (int k = n - 1; k >= 1; k--)
            {
                float sz = 0.95f - k * 0.07f;
                var seg = Geo.Prim(PrimitiveType.Sphere, visual, "Segment", new Vector3(0, 0.45f + (n - k) * 0.03f, -k * 0.55f), new Vector3(sz, sz * 0.9f, sz), skin).transform;
                Geo.Prim(PrimitiveType.Sphere, seg, "Band", Vector3.zero, new Vector3(1.04f, 0.3f, 1.04f), ring);
                segments[k] = seg; segment0[k] = seg.localPosition;
            }
            body = new GameObject("Body").transform; body.SetParent(visual, false); body.localPosition = new Vector3(0, 0.95f, 0.15f);
            Geo.Prim(PrimitiveType.Sphere, body, "Head", Vector3.zero, new Vector3(1.15f, 1.2f, 1.1f), skin);
            Geo.Prim(PrimitiveType.Sphere, body, "Mouth", new Vector3(0, -0.05f, 0.45f), new Vector3(0.7f, 0.7f, 0.35f), mouth);
            for (int k = 0; k < 10; k++)
            {
                float a = k * 36f * Mathf.Deg2Rad;
                Geo.Prim(PrimitiveType.Cube, body, "Tooth", new Vector3(Mathf.Cos(a) * 0.3f, -0.05f + Mathf.Sin(a) * 0.3f, 0.6f), new Vector3(0.07f, 0.07f, 0.14f), tooth)
                    .transform.localRotation = Quaternion.Euler(0, 0, k * 36f);
            }
            for (int sd = -1; sd <= 1; sd += 2) Geo.Prim(PrimitiveType.Sphere, body, "Eye", new Vector3(0.33f * sd, 0.38f, 0.32f), Vector3.one * 0.2f, eye);
            segments[0] = body; segment0[0] = body.localPosition;
            bodyScale0 = body.localScale;
        }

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
            if (segments != null && !attacking)
                for (int k = 1; k < segments.Length; k++)
                    if (segments[k]) segments[k].localPosition = segment0[k] + Vector3.right * Mathf.Sin(Time.time * 5f - k * 0.8f) * 0.18f * k * 0.4f;
            // idle breathing
            if (body && !attacking) body.localScale = Vector3.Scale(bodyScale0, new Vector3(1f + Mathf.Sin(Time.time * 3f + 1f) * 0.015f, 1f + Mathf.Sin(Time.time * 3f) * 0.03f, 1f + Mathf.Sin(Time.time * 3f + 1f) * 0.015f));
            if (!attacking) Arms(Mathf.Sin(Time.time * (horiz.sqrMagnitude > 0.1f ? 7f : 2f)) * (horiz.sqrMagnitude > 0.1f ? 25f : 8f));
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
            { Kind.King,  new[] { 0, 1, 2, 3, 4, 5 } },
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
                default: StartCoroutine(RockThrow(t)); break;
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
