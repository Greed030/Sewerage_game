using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sewer
{
    /// <summary>Floor hatch over the shaft. When its room boss dies it cracks; smash it with the bat (2 hits) to break through.</summary>
    public class Gate : MonoBehaviour
    {
        public static readonly List<Gate> All = new();
        public bool IsOpen { get; private set; }
        public bool Breakable { get; private set; }
        int hits;
        Vector3 basePos;
        GameObject cracks;

        void Awake() { All.Add(this); basePos = transform.position; }
        void OnDestroy() => All.Remove(this);

        /// <summary>Boss defeated: the hatch cracks and glows — now it can be smashed.</summary>
        public void Open()
        {
            if (Breakable || IsOpen) return;
            Breakable = true;
            var glow = Mat.Emissive(Mat.Hex("#FFB347"), 3f);
            cracks = new GameObject("Cracks");
            cracks.transform.position = transform.position;
            var rr = new System.Random(GetInstanceID());
            float r = transform.lossyScale.x * 0.5f;
            for (int k = 0; k < 14; k++)
            {
                float a = (float)rr.NextDouble() * 360f, dist = (float)rr.NextDouble() * r * 0.75f, len = 0.6f + (float)rr.NextDouble() * 0.9f;
                Vector3 p = transform.position + Quaternion.Euler(0, a, 0) * new Vector3(0, 0.05f, dist);
                var c = Geo.Prim(PrimitiveType.Cube, cracks.transform, "Crack", p - transform.position, new Vector3(0.07f, 0.05f, len), glow);
                c.transform.rotation = Quaternion.Euler(0, a + (float)rr.NextDouble() * 70f - 35f, 0);
            }
            StartCoroutine(Pulse());
        }

        IEnumerator Pulse()
        {
            while (!IsOpen)
            {
                transform.position = basePos + Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 6f)) * 0.04f;
                yield return null;
            }
        }

        /// <summary>Bat hit. Returns true if this hatch took the hit.</summary>
        public bool Hit(Vector3 from)
        {
            if (!Breakable || IsOpen) return false;
            hits++;
            Fx.Burst(transform.position + Vector3.up * 0.3f, new Color(1f, 0.75f, 0.4f), 14, 6f, 0.25f, 0.4f, 1.2f, "fx_star", true);
            Fx.Pop(transform.position + Vector3.up * 1.4f, hits >= 2 ? "hit_wham" : "hit_bonk", 1.5f);
            SewerGame.Instance.Shake(0.25f);
            if (hits >= 2) Break();
            else StartCoroutine(Wobble());
            return true;
        }

        IEnumerator Wobble()
        {
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Euler(Mathf.Sin(t * 60f) * 3f, 0, Mathf.Cos(t * 55f) * 3f);
                yield return null;
            }
            transform.rotation = Quaternion.identity;
        }

        void Break()
        {
            IsOpen = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            var metal = GetComponent<Renderer>() ? GetComponent<Renderer>().sharedMaterial : Mat.Get(Color.gray);
            float r = transform.lossyScale.x * 0.5f;
            Vector3 c0 = transform.position;
            // wedge-shaped pieces burst out and fall down the shaft
            for (int k = 0; k < 10; k++)
            {
                float a = k * 36f + Random.Range(-8f, 8f);
                Vector3 dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                var piece = Geo.Prim(PrimitiveType.Cube, null, "HatchPiece", c0 + dir * r * 0.5f + Vector3.up * 0.1f, new Vector3(r * 0.55f, 0.08f, r * 0.9f), metal);
                piece.transform.rotation = Quaternion.LookRotation(dir);
                SewerGame.Instance.StartCoroutine(Fall(piece.transform, dir * Random.Range(1.5f, 4f) + Vector3.up * Random.Range(4f, 7f)));
            }
            Fx.Burst(c0 + Vector3.up * 0.4f, new Color(0.6f, 0.55f, 0.5f, 0.8f), 30, 7f, 0.7f, 0.8f, 0.2f, "fx_soft");
            Fx.Burst(c0 + Vector3.up * 0.4f, Color.white, 20, 9f, 0.35f, 0.5f, 0f, "fx_star", true, Mat.Hex("#FFB347"));
            SewerGame.Instance.Shake(0.5f);
            SewerGame.Instance.HitStop(0.08f);
            Hud.Message("Hatch smashed — jump down!");
            foreach (var rd in GetComponentsInChildren<Renderer>()) rd.enabled = false;
            if (cracks) Destroy(cracks);
        }

        static IEnumerator Fall(Transform t, Vector3 vel)
        {
            Vector3 spin = Random.onUnitSphere * 540f;
            for (float time = 0; time < 2.5f; time += Time.deltaTime)
            {
                if (!t) yield break;
                vel += Vector3.down * 20f * Time.deltaTime;
                t.position += vel * Time.deltaTime;
                t.Rotate(spin * Time.deltaTime, Space.World);
                yield return null;
            }
            if (t) Object.Destroy(t.gameObject);
        }
    }
}
