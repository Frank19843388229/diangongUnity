using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ClimbPole2
{
    public class Actor2 : MonoBehaviour
    {
        public SpriteRenderer Body { get; private set; }
        SpriteRenderer shadow;
        SpriteRenderer glow;
        string pose = "idle";
        float targetHeight = 1.72f;
        float currentX;
        float sway;
        float swayVel;
        Coroutine punch;

        readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public float Height { get; private set; }
        public Vector3 Waist { get { return new Vector3(currentX + 0.02f, Height + 1.00f, -0.25f); } }
        public Vector3 Chest { get { return new Vector3(currentX + 0.02f, Height + 1.32f, -0.25f); } }
        public Vector3 Feet { get { return new Vector3(currentX, Height + 0.06f, -0.2f); } }

        public void Build()
        {
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            Body = bodyGo.AddComponent<SpriteRenderer>();
            Body.material = new Material(Shader.Find("Sprites/Default"));
            Body.sortingOrder = 5;

            var shGo = new GameObject("Shadow");
            shGo.transform.SetParent(transform, false);
            shadow = shGo.AddComponent<SpriteRenderer>();
            shadow.sprite = Art2.Dot(64, 2.0f);
            shadow.material = new Material(Shader.Find("Sprites/Default"));
            shadow.color = new Color(0f, 0f, 0f, 0.32f);
            shadow.sortingOrder = -10;
            shGo.transform.position = new Vector3(GameDefs.ActorX, 0.02f, -0.1f);
            shGo.transform.localScale = new Vector3(1.0f, 0.16f, 1f);

            var glGo = new GameObject("Glow");
            glGo.transform.SetParent(transform, false);
            glow = glGo.AddComponent<SpriteRenderer>();
            glow.sprite = Art2.Dot(64, 2.6f);
            glow.material = new Material(Shader.Find("Sprites/Default"));
            glow.color = new Color(0.16f, 0.7f, 0.78f, 0.0f);
            glow.sortingOrder = 4;

            SetPose("idle", true);
        }

        Sprite LoadPose(string name)
        {
            if (name == "climbB" || name == "top") name = "climbA";
            Sprite s;
            if (cache.TryGetValue(name, out s)) return s;
            s = Art2.Spr("actor_" + name, new Vector2(0.5f, 0f));
            cache[name] = s;
            return s;
        }

        public void SetPose(string name, bool snap = false)
        {
            pose = name;
            var s = LoadPose(name);
            if (s == null) return;
            Body.sprite = s;
            float h = 1.72f;
            targetHeight = h;
            float curH = s.rect.height / s.pixelsPerUnit;
            float k = h / Mathf.Max(0.001f, curH);
            Body.transform.localScale = new Vector3(k, k, 1f);
            currentX = name == "climbA" ? GameDefs.PoleX + 0.02f
                : name == "climbB" || name == "top" ? GameDefs.PoleX + 0.02f
                : name == "down" ? GameDefs.ActorX + 0.02f
                : GameDefs.ActorX;
            if (snap) ApplyPos();
        }

        public void SetHeight(float h)
        {
            Height = Mathf.Clamp(h, 0f, 2.2f);
            ApplyPos();
            UpdateShadow();
        }

        void ApplyPos()
        {
            transform.position = new Vector3(currentX + sway, Height, 0f);
        }

        void UpdateShadow()
        {
            if (shadow == null) return;
            float k = Mathf.Clamp01(1f - Height * 0.16f);
            shadow.transform.position = new Vector3(currentX, 0.02f, -0.1f);
            shadow.transform.localScale = new Vector3(1.05f * k, 0.17f * k, 1f);
            var c = shadow.color;
            c.a = 0.34f * Mathf.Clamp01(1f - Height * 0.18f);
            shadow.color = c;
        }

        public void Lean(float v)
        {
            sway = v * 0.16f;
            ApplyPos();
            if (Body != null) Body.transform.localRotation = Quaternion.Euler(0f, 0f, -v * 6.5f);
        }

        public void Sway(float target, float speed = 2.2f)
        {
            sway = Mathf.Lerp(sway, target, Time.deltaTime * speed);
            ApplyPos();
        }

        public void Punch()
        {
            if (punch != null) StopCoroutine(punch);
            punch = StartCoroutine(PunchRoutine());
        }

        IEnumerator PunchRoutine()
        {
            float t = 0f;
            while (t < 0.22f)
            {
                t += Time.deltaTime;
                float k = 1f + Mathf.Sin(t / 0.22f * Mathf.PI) * 0.045f;
                Body.transform.localScale = new Vector3(Body.transform.localScale.x, Body.transform.localScale.y, 1f) * 1f;
                transform.localScale = new Vector3(k, k, 1f);
                yield return null;
            }
            transform.localScale = Vector3.one;
            punch = null;
        }

        public void Flash(Color c)
        {
            StopCoroutine("FlashRoutine");
            StartCoroutine(FlashRoutine(c));
        }

        IEnumerator FlashRoutine(Color c)
        {
            glow.color = c;
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                var cc = glow.color;
                cc.a = Mathf.Lerp(c.a, 0f, t / 0.5f);
                glow.color = cc;
                yield return null;
            }
        }

        public void SetGlow(Color c)
        {
            if (glow == null) return;
            glow.color = c;
            glow.transform.position = transform.position + new Vector3(0f, 0.9f, 0.05f);
            glow.transform.localScale = new Vector3(1.4f, 2.2f, 1f);
        }
    }
}
