using System.Collections;
using UnityEngine;

namespace Sewer
{
    public enum RewardType { MaxHealth, AbilityBoost, SpeedBoost }

    /// <summary>Reward chest in optional rooms — unlocks after its boss is beaten. Opening it pops out coins and the reward.</summary>
    public class Chest : MonoBehaviour
    {
        public RewardType Reward;
        public bool Locked = true;
        bool taken;
        Transform lid;
        Light glow;
        GameObject lockObj;

        public static Chest Create(Transform parent, Vector3 pos, Quaternion rot, RewardType reward)
        {
            var g = new GameObject("Chest");
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(pos, rot);
            var root = new GameObject("Model").transform; root.SetParent(g.transform, false); root.localScale = Vector3.one * 1.35f;
            var woodA = Mat.Get(Mat.Hex("#8B5A2B"), 0.2f); var woodB = Mat.Get(Mat.Hex("#7A4C22"), 0.2f);
            var inner = Mat.Get(Mat.Hex("#2A160A"), 0.1f);
            var band = Mat.Get(Mat.Hex("#C9962F"), 0.75f, Mat.Hex("#3A2600"));
            var iron = Mat.Get(Mat.Hex("#4A4450"), 0.6f);
            var gem = Mat.Get(Mat.Hex("#FF4FCB"), 0.9f, Mat.Hex("#7A1060"));
            const float W = 1.3f, D = 0.85f, H = 0.66f;
            // body: three planks per side over a dark core (gaps read as plank seams)
            Geo.Prim(PrimitiveType.Cube, root, "Core", new Vector3(0, H / 2, 0), new Vector3(W - 0.04f, H - 0.02f, D - 0.04f), inner);
            for (int k = 0; k < 3; k++)
            {
                float y = 0.11f + k * 0.215f;
                var m = k % 2 == 0 ? woodA : woodB;
                Geo.Prim(PrimitiveType.Cube, root, "PlankF", new Vector3(0, y, D / 2 - 0.02f), new Vector3(W - 0.02f, 0.2f, 0.05f), m);
                Geo.Prim(PrimitiveType.Cube, root, "PlankB", new Vector3(0, y, -D / 2 + 0.02f), new Vector3(W - 0.02f, 0.2f, 0.05f), m);
                Geo.Prim(PrimitiveType.Cube, root, "PlankL", new Vector3(-W / 2 + 0.02f, y, 0), new Vector3(0.05f, 0.2f, D - 0.02f), m);
                Geo.Prim(PrimitiveType.Cube, root, "PlankR", new Vector3(W / 2 - 0.02f, y, 0), new Vector3(0.05f, 0.2f, D - 0.02f), m);
            }
            Geo.Prim(PrimitiveType.Cube, root, "Bottom", new Vector3(0, 0.03f, 0), new Vector3(W + 0.04f, 0.06f, D + 0.04f), woodB);
            // metal: corner posts, two bands, feet
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Geo.Prim(PrimitiveType.Cube, root, "Corner", new Vector3(sx * (W / 2), H / 2, sz * (D / 2)), new Vector3(0.1f, H + 0.02f, 0.1f), band);
                    Geo.Prim(PrimitiveType.Sphere, root, "Foot", new Vector3(sx * (W / 2 - 0.04f), 0.02f, sz * (D / 2 - 0.04f)), new Vector3(0.14f, 0.1f, 0.14f), iron);
                }
            foreach (float bx in new[] { -0.38f, 0.38f })
            {
                Geo.Prim(PrimitiveType.Cube, root, "BandF", new Vector3(bx, H / 2, D / 2 + 0.01f), new Vector3(0.11f, H, 0.03f), band);
                Geo.Prim(PrimitiveType.Cube, root, "BandB", new Vector3(bx, H / 2, -D / 2 - 0.01f), new Vector3(0.11f, H, 0.03f), band);
            }
            // glow inside (visible when open)
            Geo.Prim(PrimitiveType.Cube, root, "Treasure", new Vector3(0, H - 0.08f, 0), new Vector3(W - 0.16f, 0.06f, D - 0.16f), Mat.Emissive(Mat.Hex("#FFD34F"), 2.5f));

            // rounded lid: slats on a half-cylinder + half-disc ends, hinged at the back
            var lidPivot = new GameObject("LidPivot").transform;
            lidPivot.SetParent(root, false);
            lidPivot.localPosition = new Vector3(0, H, -D / 2);
            const int slats = 7; float rr = D / 2;
            for (int k = 0; k < slats; k++)
            {
                float a0 = Mathf.PI * k / slats, a1 = Mathf.PI * (k + 1) / slats, am = (a0 + a1) / 2;
                Vector3 sp = new Vector3(0, Mathf.Sin(am) * rr * 0.75f, rr - Mathf.Cos(am) * rr);
                var sl = Geo.Prim(PrimitiveType.Cube, lidPivot, "Slat", sp, new Vector3(W + 0.02f, 0.06f, rr * (a1 - a0) + 0.02f), k % 2 == 0 ? woodA : woodB);
                sl.transform.localRotation = Quaternion.Euler(-(am * Mathf.Rad2Deg - 90f), 0, 0);
            }
            foreach (float ex in new[] { -W / 2, W / 2 })
                for (int k = 0; k < slats; k++)
                {
                    float am = Mathf.PI * (k + 0.5f) / slats;
                    var wedge = Geo.Prim(PrimitiveType.Cube, lidPivot, "End", new Vector3(ex, Mathf.Sin(am) * rr * 0.36f, rr - Mathf.Cos(am) * rr * 0.5f), new Vector3(0.05f, Mathf.Sin(am) * rr * 0.75f + 0.04f, rr * 0.5f), woodB);
                }
            foreach (float bx in new[] { -0.38f, 0.38f })
                for (int k = 0; k < slats; k++)
                {
                    float am = Mathf.PI * (k + 0.5f) / slats;
                    var bd = Geo.Prim(PrimitiveType.Cube, lidPivot, "LidBand", new Vector3(bx, Mathf.Sin(am) * (rr * 0.75f + 0.035f), rr - Mathf.Cos(am) * (rr + 0.035f)), new Vector3(0.11f, 0.03f, rr * Mathf.PI / slats + 0.03f), band);
                    bd.transform.localRotation = Quaternion.Euler(-(am * Mathf.Rad2Deg - 90f), 0, 0);
                }
            // lock plate + keyhole + gem (falls off when opened)
            var lk = new GameObject("Lock").transform; lk.SetParent(root, false); lk.localPosition = new Vector3(0, H - 0.06f, D / 2 + 0.04f);
            Geo.Prim(PrimitiveType.Cube, lk, "Plate", Vector3.zero, new Vector3(0.26f, 0.3f, 0.05f), band);
            Geo.Prim(PrimitiveType.Cylinder, lk, "Keyhole", new Vector3(0, 0.03f, 0.03f), new Vector3(0.07f, 0.01f, 0.07f), inner).transform.localRotation = Quaternion.Euler(90, 0, 0);
            Geo.Prim(PrimitiveType.Sphere, lk, "Gem", new Vector3(0, 0.2f, 0.02f), Vector3.one * 0.1f, gem);

            var col = g.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0, 0.7f, 0);
            col.size = new Vector3(2.6f, 1.8f, 2.4f);
            var solid = new GameObject("Solid"); solid.transform.SetParent(g.transform, false);
            var sc = solid.AddComponent<BoxCollider>(); sc.center = new Vector3(0, 0.45f, 0); sc.size = new Vector3(W * 1.35f, 0.9f, D * 1.35f);
            var c = g.AddComponent<Chest>();
            c.Reward = reward;
            c.lid = lidPivot;
            c.lockObj = lk.gameObject;
            c.glow = Geo.PointLight(g.transform, pos + Vector3.up * 1.2f, Mat.Hex("#FFD34F"), 6f, 0f);
            c.glow.transform.SetParent(g.transform, true);
            return c;
        }

        void OnTriggerEnter(Collider other)
        {
            if (taken) return;
            var p = other.GetComponentInParent<Player>();
            if (p == null) return;
            if (Locked)
            {
                Hud.Message("The chest is locked — defeat the room guard");
                StartCoroutine(Rattle());
                return;
            }
            taken = true;
            StartCoroutine(Open(p));
        }

        IEnumerator Rattle()
        {
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                lid.localRotation = Quaternion.Euler(-Mathf.Abs(Mathf.Sin(t * 60f)) * 6f, 0, 0);
                yield return null;
            }
            lid.localRotation = Quaternion.identity;
        }

        IEnumerator Open(Player p)
        {
            // lock pops off, the chest shakes, then the lid flies open with a bounce
            if (lockObj) StartCoroutine(Loot.Fling(lockObj.transform, transform.forward * 2f + Vector3.up * 3f, transform.position.y));
            Vector3 basePos = transform.position;
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                transform.position = basePos + new Vector3(Mathf.Sin(t * 70f), 0, Mathf.Cos(t * 63f)) * 0.03f;
                yield return null;
            }
            transform.position = basePos;
            Fx.Pop(basePos + Vector3.up * 2.2f, "hit_wham", 1.4f);
            Fx.Burst(basePos + Vector3.up * 1.1f, Mat.Hex("#FFE45C"), 26, 6f, 0.35f, 0.9f, 0.3f, "fx_star", true, Color.white, 0.4f);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.45f)
            {
                float e = 1 - Mathf.Pow(1 - t, 3);
                float over = Mathf.Sin(t * Mathf.PI * 2.5f) * (1 - t) * 18f;
                lid.localRotation = Quaternion.Euler(-(110f * e + over), 0, 0);
                if (glow) glow.intensity = 5f * t;
                yield return null;
            }
            Loot.Spray(basePos + Vector3.up * 1.0f, basePos.y, p, 16);
            yield return Loot.RewardItem(basePos + Vector3.up * 1.0f, Reward, p);
            p.ApplyReward(Reward);
            for (float t = 0; t < 1; t += Time.deltaTime / 1.5f)
            {
                if (glow) glow.intensity = Mathf.Lerp(5f, 1.2f, t);
                yield return null;
            }
        }
    }

    /// <summary>Loot effects: coins spraying out of a chest and the reward item flying to the player.</summary>
    public static class Loot
    {
        static Material gold, red, cyan, lime;

        public static IEnumerator Fling(Transform t, Vector3 vel, float floorY)
        {
            t.SetParent(null, true);
            Vector3 spin = Random.onUnitSphere * 720f;
            for (float time = 0; time < 2.5f; time += Time.deltaTime)
            {
                vel += Vector3.down * 18f * Time.deltaTime;
                t.position += vel * Time.deltaTime;
                t.Rotate(spin * Time.deltaTime, Space.World);
                if (t.position.y < floorY + 0.05f && vel.y < 0) { t.position = new Vector3(t.position.x, floorY + 0.05f, t.position.z); vel = new Vector3(vel.x * 0.5f, -vel.y * 0.35f, vel.z * 0.5f); spin *= 0.4f; }
                yield return null;
            }
            Object.Destroy(t.gameObject);
        }

        public static void Spray(Vector3 from, float floorY, Player p, int count)
        {
            gold ??= Mat.Get(Mat.Hex("#FFC93C"), 0.9f, Mat.Hex("#7A5200"));
            for (int i = 0; i < count; i++)
            {
                var c = Geo.Prim(PrimitiveType.Cylinder, null, "Coin", from, new Vector3(0.26f, 0.025f, 0.26f), gold);
                Vector3 v = Quaternion.Euler(0, Random.Range(0, 360f), 0) * new Vector3(0, 0, Random.Range(1.2f, 3.2f)) + Vector3.up * Random.Range(5f, 8f);
                SewerGame.Instance.StartCoroutine(Coin(c.transform, v, floorY, p, Random.Range(1.0f, 1.6f)));
            }
        }

        static IEnumerator Coin(Transform c, Vector3 vel, float floorY, Player p, float magnetAt)
        {
            float spin = Random.Range(400f, 900f);
            for (float t = 0; t < magnetAt; t += Time.deltaTime)
            {
                if (!c) yield break;
                vel += Vector3.down * 20f * Time.deltaTime;
                c.position += vel * Time.deltaTime;
                c.Rotate(spin * Time.deltaTime, 0, spin * 0.3f * Time.deltaTime, Space.World);
                if (c.position.y < floorY + 0.03f && vel.y < 0) { c.position = new Vector3(c.position.x, floorY + 0.03f, c.position.z); vel = new Vector3(vel.x * 0.6f, -vel.y * 0.4f, vel.z * 0.6f); }
                yield return null;
            }
            // fly into the player
            Vector3 a = c.position;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.35f)
            {
                if (!c || !p) yield break;
                Vector3 b = p.transform.position + Vector3.up * 1.1f;
                c.position = Vector3.Lerp(a, b, t * t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.8f;
                c.localScale = new Vector3(0.26f, 0.025f, 0.26f) * (1 - 0.6f * t);
                yield return null;
            }
            if (c) { Fx.Burst(c.position, Mat.Hex("#FFE45C"), 4, 2f, 0.15f, 0.25f, 0f, "fx_star", true); Object.Destroy(c.gameObject); }
        }

        /// <summary>The reward rises out of the chest spinning, hovers, then zooms into the player.</summary>
        public static IEnumerator RewardItem(Vector3 from, RewardType type, Player p)
        {
            red ??= Mat.Emissive(Mat.Hex("#FF3B6B"), 2.2f);
            cyan ??= Mat.Emissive(Mat.Hex("#3EF4FF"), 2.2f);
            lime ??= Mat.Emissive(Mat.Hex("#7CFF3A"), 2.2f);
            var item = new GameObject("Reward").transform;
            item.position = from;
            Color lightCol;
            if (type == RewardType.MaxHealth)
            {
                // heart: two spheres + a rotated cube
                Geo.Prim(PrimitiveType.Sphere, item, "L", new Vector3(-0.17f, 0.1f, 0), Vector3.one * 0.42f, red);
                Geo.Prim(PrimitiveType.Sphere, item, "R", new Vector3(0.17f, 0.1f, 0), Vector3.one * 0.42f, red);
                Geo.Prim(PrimitiveType.Cube, item, "Tip", new Vector3(0, -0.1f, 0), new Vector3(0.36f, 0.36f, 0.3f), red).transform.localRotation = Quaternion.Euler(0, 0, 45);
                lightCol = Mat.Hex("#FF3B6B");
            }
            else if (type == RewardType.AbilityBoost)
            {
                // star crystal
                for (int k = 0; k < 5; k++)
                    Geo.Prim(PrimitiveType.Cube, item, "Ray", Quaternion.Euler(0, 0, k * 72f) * new Vector3(0, 0.2f, 0), new Vector3(0.16f, 0.42f, 0.16f), cyan).transform.localRotation = Quaternion.Euler(0, 0, k * 72f);
                Geo.Prim(PrimitiveType.Sphere, item, "Core", Vector3.zero, Vector3.one * 0.26f, cyan);
                lightCol = Mat.Hex("#3EF4FF");
            }
            else
            {
                // speed: three chevrons
                for (int k = 0; k < 3; k++)
                    foreach (float s in new[] { -1f, 1f })
                        Geo.Prim(PrimitiveType.Cube, item, "Chevron", new Vector3(s * 0.12f, -0.2f + k * 0.2f, 0), new Vector3(0.32f, 0.09f, 0.1f), lime).transform.localRotation = Quaternion.Euler(0, 0, -s * 35f);
                lightCol = Mat.Hex("#7CFF3A");
            }
            var l = Geo.PointLight(item, from, lightCol, 5f, 3f); l.transform.SetParent(item, true);
            // rise + grow + spin
            for (float t = 0; t < 1; t += Time.deltaTime / 0.6f)
            {
                float e = 1 - Mathf.Pow(1 - t, 3);
                item.position = from + Vector3.up * 1.6f * e;
                item.localScale = Vector3.one * Mathf.Lerp(0.2f, 1.6f, e);
                item.Rotate(0, 720f * Time.deltaTime, 0, Space.World);
                yield return null;
            }
            Fx.Burst(item.position, lightCol, 18, 4f, 0.3f, 0.6f, 0f, "fx_star", true, Color.white);
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                item.position = from + Vector3.up * (1.6f + Mathf.Sin(t * 8f) * 0.08f);
                item.Rotate(0, 240f * Time.deltaTime, 0, Space.World);
                yield return null;
            }
            Vector3 a = item.position;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.4f)
            {
                if (!p) break;
                item.position = Vector3.Lerp(a, p.transform.position + Vector3.up * 1.2f, t * t);
                item.localScale = Vector3.one * Mathf.Lerp(1.6f, 0.3f, t);
                yield return null;
            }
            if (p)
            {
                Fx.Burst(p.transform.position + Vector3.up * 1.2f, lightCol, 30, 6f, 0.35f, 0.7f, 0f, "fx_star", true, Color.white, 0.5f);
                SewerGame.Instance.StartCoroutine(Fx.Flash(p.transform.position + Vector3.up, lightCol, 10f, 0.35f));
            }
            Object.Destroy(item.gameObject);
        }
    }

    /// <summary>The crown — touch it to win.</summary>
    public class Crown : MonoBehaviour
    {
        public static Crown Create(Vector3 pos)
        {
            var g = new GameObject("Crown");
            g.transform.position = pos;
            var gold = Mat.Get(Mat.Hex("#FFC93C"), 0.85f, Mat.Hex("#7A5200"));
            var gem = Mat.Get(Mat.Hex("#E0245E"), 0.9f, Mat.Hex("#5A0018"));
            Geo.Prim(PrimitiveType.Cylinder, g.transform, "Band", Vector3.zero, new Vector3(0.9f, 0.18f, 0.9f), gold);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                var p = Geo.Prim(PrimitiveType.Cube, g.transform, "Point", new Vector3(Mathf.Cos(a) * 0.38f, 0.3f, Mathf.Sin(a) * 0.38f), new Vector3(0.14f, 0.42f, 0.14f), gold);
                p.transform.localRotation = Quaternion.Euler(0, -i * 60f, 45f * 0) * Quaternion.Euler(0, 45, 0);
                Geo.Prim(PrimitiveType.Sphere, g.transform, "Tip", new Vector3(Mathf.Cos(a) * 0.38f, 0.56f, Mathf.Sin(a) * 0.38f), Vector3.one * 0.13f, gold);
            }
            Geo.Prim(PrimitiveType.Sphere, g.transform, "Gem", new Vector3(0, 0.05f, -0.45f), Vector3.one * 0.18f, gem);
            var l = Geo.PointLight(g.transform, pos + Vector3.up * 0.6f, Mat.Hex("#FFD36B"), 6f, 3f);
            l.transform.SetParent(g.transform, true);
            var col = g.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 1.7f;
            return g.AddComponent<Crown>();
        }

        void Update()
        {
            transform.Rotate(0, 60 * Time.deltaTime, 0, Space.World);
            transform.position += Vector3.up * Mathf.Sin(Time.time * 2f) * 0.002f;
        }

        void OnTriggerEnter(Collider other)
        {
            var p = other.GetComponentInParent<Player>();
            if (p == null || SewerGame.Instance.Finished) return;
            transform.SetParent(p.transform, true);
            transform.localPosition = new Vector3(0, 2.3f, 0);
            enabled = false;
            SewerGame.Instance.Win(p);
        }
    }
}
