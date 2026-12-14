using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ClimbPole2
{
    public class Stage2 : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public RopeLine Rope { get; private set; }

        readonly List<GameObject> spots = new List<GameObject>();
        Vector3 camBase;
        float shakeT, shakeDur, shakeMag;
        Transform poleRoot;

        public void Build(Camera cam)
        {
            Cam = cam;
            camBase = cam.transform.position;

            // 训练室实景（按人物与电杆的真实比例铺满视野）
            var bg = Art2.WorldSprite("Backdrop", "bg_room", new Vector3(0f, 2.17f, 12f), new Vector2(9.42f, 4.95f), -100);
            bg.transform.SetParent(transform, false);
            bg.color = new Color(0.90f, 0.92f, 0.94f, 1f);

            // 画面下缘补一层地面阴影，避免照片底部露边
            Solid("FloorFill", new Color(0.10f, 0.14f, 0.09f, 1f), new Vector3(0f, -0.62f, 11f), new Vector2(11f, 0.9f), -101);
            Solid("FloorFill2", new Color(0.22f, 0.30f, 0.18f, 1f), new Vector3(0f, -0.28f, 11f), new Vector2(11f, 0.12f), -100);

            // 电杆直接使用实景照片中的杆体，只补一层轻微的侧光让杆子更立体
            poleRoot = new GameObject("PoleRoot").transform;
            poleRoot.SetParent(transform, false);
            RimLight(new Vector3(GameDefs.PoleX - 0.08f, 2.2f, 0.4f), new Vector2(0.22f, 4.6f));

            // 窗口暖光
            var light = Art2.WorldSprite("WindowLight", "floor", new Vector3(-3.0f, 2.4f, 2f), new Vector2(4.4f, 4.6f), 30);
            if (light != null)
            {
                light.sprite = Art2.Dot(128, 2.4f);
                light.color = new Color(1f, 0.95f, 0.82f, 0.06f);
                light.transform.SetParent(transform, false);
            }

            // 浮尘
            var dustGo = new GameObject("Dust");
            dustGo.transform.SetParent(transform, false);
            var dust = dustGo.AddComponent<DustMotes>();
            dust.Build(new Bounds(new Vector3(0f, 2.0f, 0f), new Vector3(9f, 4.4f, 0.1f)), 26);

            // 安全绳
            var ropeGo = new GameObject("RopeSystem");
            ropeGo.transform.SetParent(transform, false);
            Rope = ropeGo.AddComponent<RopeLine>();
            Rope.Build();
        }

        SpriteRenderer Solid(string name, Color color, Vector3 pos, Vector2 size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art2.Solid(color);
            sr.material = new Material(Shader.Find("Sprites/Default"));
            sr.color = Color.white;
            sr.sortingOrder = order;
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x / 0.04f, size.y / 0.04f, 1f);
            return sr;
        }
        void RimLight(Vector3 pos, Vector2 size)
        {
            var go = new GameObject("PoleRim");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art2.VerticalGradient(new Color(1f, 0.98f, 0.9f, 0f), new Color(1f, 0.98f, 0.9f, 0.14f), 96);
            sr.material = new Material(Shader.Find("Sprites/Default"));
            sr.sortingOrder = -19;
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x / 0.04f, size.y / 0.96f, 1f);
        }

        void AddBand(float y, float h)
        {
            var tex = new Texture2D(64, 32, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            var px = new Color32[64 * 32];
            for (int yy = 0; yy < 32; yy++)
            for (int xx = 0; xx < 64; xx++)
            {
                int stripe = ((xx + yy) / 8) % 2;
                Color c = stripe == 0 ? new Color(0.93f, 0.72f, 0.10f) : new Color(0.08f, 0.08f, 0.08f);
                px[yy * 64 + xx] = c;
            }
            tex.SetPixels32(px); tex.Apply(false, false);
            var spr = Sprite.Create(tex, new Rect(0, 0, 64, 32), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            var go = new GameObject("Band");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.material = new Material(Shader.Find("Sprites/Default"));
            sr.sortingOrder = -18;
            go.transform.position = new Vector3(GameDefs.PoleX, y, 0.3f);
            go.transform.localScale = new Vector3(0.42f / 0.64f, h / 0.32f, 1f);
        }

        public void Shake(float duration, float magnitude)
        {
            shakeDur = Mathf.Max(shakeDur, duration);
            shakeT = Mathf.Max(shakeT, duration);
            shakeMag = Mathf.Max(shakeMag, magnitude);
        }

        void LateUpdate()
        {
            if (Cam == null) return;
            float breathe = Mathf.Sin(Time.time * 0.5f) * 0.012f;
            Vector3 pos = camBase + new Vector3(0f, breathe, 0f);
            if (shakeT > 0f)
            {
                shakeT -= Time.deltaTime;
                float k = Mathf.Clamp01(shakeT / Mathf.Max(0.001f, shakeDur));
                pos += (Vector3)(UnityEngine.Random.insideUnitCircle * shakeMag * k);
                if (shakeT <= 0f) { shakeMag = 0f; shakeDur = 0f; }
            }
            Cam.transform.position = pos;
        }

        // ------------------------------------------------------------- hotspots
        public void ClearSpots()
        {
            for (int i = 0; i < spots.Count; i++)
                if (spots[i] != null) Destroy(spots[i]);
            spots.Clear();
        }

        GameObject MakeSpot(string name, Vector3 pos, float radius, Color color, Action onClick, int order = 20)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art2.Ring(128, color, 7f);
            sr.material = new Material(Shader.Find("Sprites/Default"));
            sr.sortingOrder = order;
            go.transform.localScale = new Vector3(radius, radius, 1f);
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.5f;
            col.isTrigger = true;
            var hs = go.AddComponent<Hotspot>();
            hs.onClick = onClick;
            hs.ring = sr;
            hs.SetBase(go.transform.localScale);
            spots.Add(go);
            return go;
        }

        public void ShowBodySpots(Action<int> onClick)
        {
            ClearSpots();
            Vector3 basePos = new Vector3(GameDefs.ActorX, ActorY, 0f);
            MakeSpot("Dring", basePos + new Vector3(0.04f, 1.30f, -0.2f), 0.34f, GameDefs.Accent, () => onClick(0));
            MakeSpot("Waist", basePos + new Vector3(0.04f, 0.98f, -0.2f), 0.34f, GameDefs.Accent, () => onClick(1));
            MakeSpot("Leg", basePos + new Vector3(0.08f, 0.74f, -0.2f), 0.34f, GameDefs.Accent, () => onClick(2));
        }

        public float ActorY = 0f;

        public void ShowAnchors(Action<int> onClick, float actorY)
        {
            ClearSpots();
            float[] heights = { 3.60f, 3.10f, 2.70f };
            for (int i = 0; i < heights.Length; i++)
            {
                int idx = i;
                MakeSpot("Anchor" + i, new Vector3(GameDefs.PoleX + 0.22f, heights[i], -0.3f),
                    0.30f, i == 0 ? GameDefs.Good : GameDefs.Warn, () => onClick(idx), 22);
            }
        }

        public Vector3 AnchorPoint(int i)
        {
            float[] heights = { 3.60f, 3.10f, 2.70f };
            return new Vector3(GameDefs.PoleX + 0.22f, heights[Mathf.Clamp(i, 0, 2)], -0.3f);
        }

        public Vector3 PoleTopPoint(float y)
        {
            return new Vector3(GameDefs.PoleX + 0.18f, y, -0.2f);
        }
    }
}
