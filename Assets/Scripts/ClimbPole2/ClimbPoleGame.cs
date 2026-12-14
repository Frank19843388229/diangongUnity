using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClimbPole2
{
    /// <summary>登杆作业 7 步流程的状态机与评分。</summary>
    public class ClimbPoleGame : MonoBehaviour
    {
        public const string LevelScene = "ClimbPole2";
        public const string LevelSelectScene = "LevelSelect";

        Stage2 stage;
        Actor2 actor;
        Hud hud;
        StepDef[] steps;

        int step;
        int score = 100;
        float time;
        float height;
        bool busy;
        bool running;
        bool finished;

        bool balancing;
        float balanceT;
        float sway;
        float swayVel;
        float hitCooldown;
        int lastFoot = -1;

        readonly bool[] checks = new bool[3];
        readonly bool[] removed = new bool[3];
        int teardownStage;
        readonly List<string> notes = new List<string>();

        public void Init(Camera cam)
        {
            steps = GameDefs.Steps();

            var stageGo = new GameObject("Stage2");
            stageGo.transform.SetParent(transform, false);
            stage = stageGo.AddComponent<Stage2>();
            stage.Build(cam);

            var actorGo = new GameObject("Actor2");
            actorGo.transform.SetParent(transform, false);
            actor = actorGo.AddComponent<Actor2>();
            actor.Build();

            hud = Hud.Create(transform);
            hud.onBack = Back;
            hud.onGearClick = OnGearClick;

            UiKit.EnsureEventSystem();
            var router = cam.gameObject.GetComponent<ClickRouter>();
            if (router == null) router = cam.gameObject.AddComponent<ClickRouter>();
            router.cam = cam;

            running = true;
            hud.SetScore(score);
            hud.SetTime(0f);
            EnterStep(0);
        }

        void Update()
        {
            if (running && !finished)
            {
                time += Time.deltaTime;
                hud.SetTime(time);
            }
            if (!balancing) return;

            float dt = Time.deltaTime;
            balanceT -= dt;
            hitCooldown -= dt;

            swayVel += Random.Range(-1f, 1f) * dt * 1.15f;
            swayVel += -sway * dt * 0.85f;
            sway += swayVel * dt;

            if (Mathf.Abs(sway) >= 1f)
            {
                sway = Mathf.Sign(sway);
                if (hitCooldown <= 0f)
                {
                    hitCooldown = 1.3f;
                    Penalty(6, "杆上作业重心偏移过大，险些失去平衡");
                    stage.Shake(0.22f, 0.035f);
                    hud.Toast("重心偏移！保持三点接触", GameDefs.Bad);
                }
                swayVel *= -0.15f;
                sway *= 0.55f;
            }

            actor.Lean(sway);
            hud.ShowBalance(sway);

            if (balanceT <= 0f)
            {
                balancing = false;
                EndBalance();
            }
        }

        // ------------------------------------------------------------ steps
        void EnterStep(int i)
        {
            step = i;
            busy = false;
            var d = steps[i];
            hud.SetStep(i, steps.Length, d.Phase, d.Title, d.Hint);
            hud.ClearAction();
            hud.HideBalance();
            hud.HideHeight();
            stage.ClearSpots();

            switch (i)
            {
                case 0: SetupHarness(); break;
                case 1: SetupRope(); break;
                case 2: SetupClasp(); break;
                case 3: SetupClimb(); break;
                case 4: SetupAnchor(); break;
                case 5: SetupBalance(); break;
                case 6: SetupDescend(); break;
            }
        }

        // ---- 0 检查安全带
        void SetupHarness()
        {
            hud.SetGear(Gear.Harness, 1);
            hud.SetGear(Gear.Rope, 0);
            hud.SetGear(Gear.Clasp, 0);
            hud.SetActiveGear(Gear.Harness);
            hud.ShowChoices("先取用并穿戴全身式安全带", new[] { "穿戴安全带" }, null, _ => EquipHarness());
        }

        void EquipHarness()
        {
            if (step != 0 || busy) return;
            if (checks[0] || checks[1] || checks[2]) return;
            hud.SetGear(Gear.Harness, 2);
            hud.SetActiveGear(null);
            hud.Toast("已穿戴全身式安全带", GameDefs.Good);
            actor.Flash(new Color(0.2f, 0.9f, 0.7f, 0.25f));
            stage.ShowBodySpots(OnCheck);
            ShowHarnessChecks();
        }

        void ShowHarnessChecks()
        {
            string[] labels =
            {
                (checks[0] ? "✓ " : "") + "D 形环",
                (checks[1] ? "✓ " : "") + "腰带",
                (checks[2] ? "✓ " : "") + "腿带"
            };
            string[] subs = { "胸前主挂点", "腰部承力带", "腿部调节带" };
            hud.ShowChoices("点击角色身上的检查点，确认三处受力件", labels, subs, OnCheck);
        }

        void OnCheck(int i)
        {
            if (step != 0 || busy || i < 0 || i > 2) return;
            if (checks[i]) return;
            checks[i] = true;
            string[] names = { "D 形环", "腰带", "腿带" };
            hud.Toast(names[i] + "检查合格", GameDefs.Good);
            if (checks[0] && checks[1] && checks[2])
            {
                busy = true;
                stage.ClearSpots();
                hud.ClearAction();
                hud.SetPrompt("安全带检查合格");
                hud.Toast("安全带完好，可以开始登杆准备", GameDefs.Good);
                StartCoroutine(Next(1, 0.9f));
            }
            else ShowHarnessChecks();
        }

        // ---- 1 安全绳冲击试验
        void SetupRope()
        {
            hud.SetGear(Gear.Harness, 2);
            hud.SetGear(Gear.Rope, 1);
            hud.SetGear(Gear.Clasp, 0);
            hud.SetActiveGear(Gear.Rope);
            hud.ShowChoices("取用安全绳，系挂到电杆上", new[] { "取用安全绳" }, null, _ => EquipRope());
        }

        void EquipRope()
        {
            if (step != 1 || busy) return;
            hud.SetGear(Gear.Rope, 2);
            hud.SetActiveGear(null);
            stage.Rope.Show(new Vector3(GameDefs.PoleX + 0.18f, 2.72f, -0.2f), actor.Waist, 0.10f);
            hud.Toast("安全绳已系挂，准备冲击试验", GameDefs.Good);
            hud.ShowHold("对安全绳施加冲击载荷，检查绳体、缓冲器与挂钩",
                "长按 2 秒 · 安全绳冲击试验", 2f, () =>
                {
                    stage.Shake(0.30f, 0.05f);
                    stage.Rope.SetStretch(0.5f);
                    StartCoroutine(ReleaseRope());
                },
                () => hud.Toast("受力时间不足 2 秒，请重新试验", GameDefs.Warn));
        }

        IEnumerator ReleaseRope()
        {
            yield return new WaitForSeconds(0.35f);
            stage.Rope.SetStretch(0f);
            hud.Toast("安全绳冲击试验合格", GameDefs.Good);
            hud.SetGear(Gear.Clasp, 1);
            busy = true;
            yield return new WaitForSeconds(0.9f);
            EnterStep(2);
        }

        // ---- 2 脚扣冲击试验
        void SetupClasp()
        {
            hud.SetGear(Gear.Harness, 2);
            hud.SetGear(Gear.Rope, 2);
            hud.SetGear(Gear.Clasp, 1);
            hud.SetActiveGear(Gear.Clasp);
            hud.ShowChoices("取用脚扣，穿戴到双脚", new[] { "领取脚扣" }, null, _ => EquipClasp());
        }

        void EquipClasp()
        {
            if (step != 2 || busy) return;
            hud.SetGear(Gear.Clasp, 2);
            hud.SetActiveGear(null);
            hud.Toast("脚扣已穿戴", GameDefs.Good);
            hud.ShowHold("在电杆上试踩，确认脚扣不打滑、不脱口",
                "长按 2 秒 · 脚扣冲击试验", 2f, () =>
                {
                    stage.Shake(0.34f, 0.06f);
                    StartCoroutine(ClaspDone());
                },
                () => hud.Toast("受力时间不足 2 秒，请重新试验", GameDefs.Warn));
        }

        IEnumerator ClaspDone()
        {
            yield return new WaitForSeconds(0.3f);
            hud.Toast("脚扣冲击试验合格", GameDefs.Good);
            busy = true;
            yield return new WaitForSeconds(0.9f);
            EnterStep(3);
        }

        // ---- 3 登杆
        void SetupClimb()
        {
            height = 0f;
            lastFoot = -1;
            actor.SetPose("climbA", true);
            actor.SetHeight(0f);
            hud.ShowHeight(0f, 2f);
            hud.ShowChoices("左右脚交替踩踏上杆，不要连续使用同一只脚",
                new[] { "左脚 ↑", "右脚 ↑" },
                new[] { "踩实后换脚", "踩实后换脚" },
                OnClimb);
        }

        void OnClimb(int foot)
        {
            if (step != 3 || busy) return;
            if (foot == lastFoot)
            {
                Penalty(8, "上升途中同一只脚连续用力，脚扣存在交叉脱扣风险");
                stage.Shake(0.3f, 0.05f);
                hud.Toast("脚扣交叉！应左右脚交替", GameDefs.Bad);
                return;
            }
            lastFoot = foot;
            height = Mathf.Min(2f, height + 0.29f);
            actor.SetPose(foot == 0 ? "climbA" : "climbB");
            actor.SetHeight(height);
            hud.ShowHeight(height, 2f);
            stage.Shake(0.06f, 0.008f);

            if (height >= 1.98f)
            {
                height = 2f;
                busy = true;
                actor.SetPose("top");
                actor.SetHeight(2f);
                hud.ShowHeight(2f, 2f);
                hud.ClearAction();
                hud.SetPrompt("已到达 2 米作业位置");
                hud.Toast("到达作业高度", GameDefs.Good);
                StartCoroutine(Next(4, 0.9f));
            }
        }

        // ---- 4 挂安全绳
        void SetupAnchor()
        {
            height = 2f;
            actor.SetPose("top", true);
            actor.SetHeight(2f);
            hud.ShowHeight(2f, 2f);
            stage.ShowAnchors(OnAnchor, height);
            hud.ShowChoices("安全绳必须高挂低用：选择高于腰部的挂点",
                new[] { "横担挂点", "抱箍挂点", "脚钉挂点" },
                new[] { "3.60 m · 高于腰部", "3.10 m · 略低于腰部", "2.70 m · 明显偏低" },
                OnAnchor);
        }

        void OnAnchor(int i)
        {
            if (step != 4 || busy) return;
            if (i == 0)
            {
                busy = true;
                stage.ClearSpots();
                stage.Rope.Show(stage.AnchorPoint(0), actor.Waist, 0.08f);
                hud.ClearAction();
                hud.SetPrompt("安全绳已高挂低用");
                hud.Toast("挂点正确：高挂低用", GameDefs.Good);
                StartCoroutine(Next(5, 0.9f));
            }
            else
            {
                Penalty(15, "安全绳挂点低于腰部，属于低挂高用");
                stage.Shake(0.4f, 0.06f);
                hud.Toast("低挂高用！坠落距离过大，请重新选择", GameDefs.Bad);
            }
        }

        // ---- 5 杆上作业
        void SetupBalance()
        {
            height = 2f;
            actor.SetPose("top", true);
            actor.SetHeight(2f);
            hud.ShowHeight(2f, 2f);
            hud.EnsureBalance();
            hud.ShowBalance(0f);
            hud.ShowChoices("保持三点接触，坚持 8 秒完成杆上作业",
                new[] { "← 向左修正", "向右修正 →" }, null, FixBalance);

            sway = 0f;
            swayVel = 0f;
            balanceT = 8f;
            hitCooldown = 0f;
            balancing = true;
        }

        void FixBalance(int dir)
        {
            if (!balancing) return;
            sway += dir == 0 ? -0.32f : 0.32f;
            sway = Mathf.Clamp(sway, -1f, 1f);
        }

        void EndBalance()
        {
            actor.Lean(0f);
            hud.HideBalance();
            hud.ClearAction();
            hud.SetPrompt("杆上作业完成");
            hud.Toast("杆上作业完成，准备下杆", GameDefs.Good);
            StartCoroutine(Next(6, 0.9f));
        }

        // ---- 6 下杆与收尾
        void SetupDescend()
        {
            height = 2f;
            actor.SetPose("down", true);
            actor.SetHeight(2f);
            hud.ShowHeight(2f, 2f);
            hud.ShowChoices("逐级下杆，直至回到地面", new[] { "下杆 ↓" }, null, _ => OnDescend());
        }

        void OnDescend()
        {
            if (step != 6 || busy) return;
            height -= 0.55f;
            if (height <= 0f)
            {
                height = 0f;
                actor.SetHeight(0f);
                hud.HideHeight();
                stage.Rope.Hide();
                BeginTeardown();
                return;
            }
            actor.SetHeight(height);
            hud.ShowHeight(height, 2f);
        }

        void BeginTeardown()
        {
            busy = false;
            teardownStage = 0;
            removed[0] = removed[1] = removed[2] = false;
            hud.ClearAction();
            hud.SetPrompt("依次拆除安全绳、脚扣、安全带");
            hud.Toast("已回到地面，开始拆除工器具", GameDefs.Good);
            ShowTeardown();
        }

        void ShowTeardown()
        {
            string[] labels =
            {
                (removed[0] ? "✓ " : "") + "安全带",
                (removed[1] ? "✓ " : "") + "安全绳",
                (removed[2] ? "✓ " : "") + "脚扣"
            };
            hud.ShowChoices("拆除顺序：安全绳 → 脚扣 → 安全带", labels, null, OnTeardown);
        }

        void OnTeardown(int i)
        {
            if (busy || finished) return;
            if (i < 0 || i > 2 || removed[i]) return;
            int[] order = { 1, 2, 0 };
            if (i != order[Mathf.Clamp(teardownStage, 0, 2)])
            {
                Penalty(5, "收尾时工器具拆除顺序不正确");
                hud.Toast("顺序不对：先拆安全绳", GameDefs.Warn);
                return;
            }
            removed[i] = true;
            teardownStage++;
            hud.SetGear((Gear)i, 3);
            stage.ClearSpots();
            if (teardownStage >= 3)
            {
                busy = true;
                hud.ClearAction();
                hud.SetPrompt("全部工器具已拆除");
                Finish();
                return;
            }
            hud.Toast("已拆除" + new[] { "安全带", "安全绳", "脚扣" }[i], GameDefs.Good);
            ShowTeardown();
        }

        // ------------------------------------------------------------ helpers
        void OnGearClick(Gear gear)
        {
            if (finished) return;
            if (step == 0 && gear == Gear.Harness) EquipHarness();
            else if (step == 1 && gear == Gear.Rope) EquipRope();
            else if (step == 2 && gear == Gear.Clasp) EquipClasp();
            else hud.Toast("按当前步骤操作", GameDefs.Warn);
        }

        void Penalty(int value, string note)
        {
            score = Mathf.Max(0, score - value);
            hud.SetScore(score);
            if (!notes.Contains(note)) notes.Add(note);
        }

        IEnumerator Next(int index, float delay)
        {
            yield return new WaitForSeconds(delay);
            EnterStep(index);
        }

        void Finish()
        {
            finished = true;
            running = false;
            balancing = false;
            hud.HideBalance();
            hud.HideHeight();
            score = Mathf.Max(0, score);
            hud.SetScore(score);
            int stars = score >= 95 ? 3 : score >= 80 ? 2 : 1;
            var list = new List<string>();
            if (notes.Count == 0) list.Add("全程按规程操作，动作规范，未出现扣分项。");
            else
            {
                list.Add("扣分项：");
                list.AddRange(notes);
            }
            list.Add("用时 " + Mathf.FloorToInt(time / 60f).ToString("00") + ":" + Mathf.FloorToInt(time % 60f).ToString("00"));
            hud.ShowResult(score, stars, list, Replay, Back);
        }

        void Replay()
        {
            SceneManager.LoadScene(LevelScene);
        }

        void Back()
        {
            SceneManager.LoadScene(LevelSelectScene);
        }
    }
}
