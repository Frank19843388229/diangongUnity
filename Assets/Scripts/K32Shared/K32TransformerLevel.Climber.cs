using UnityEngine;
using UnityEngine.UI;
using K31Shared;

namespace K32Shared
{
    public abstract partial class K32TransformerLevel
    {
        // ============================================================ 阶段 7：梯子 + 电工爬杆动画（UsesClimber 的关卡）
        // 需要杆上作业的步骤（K32-03 第 4 步拆 2# 接地线，opStep == 3，由子类 ClimberNeedsTop 指定）：
        // 进入该步时电工才从梯脚沿梯子爬到杆顶；该步做完立刻爬回地面，其余步骤都在地面。
        //
        // 人物用项目现成的电工部件素材（Assets/Art/Characters/Worker → 拷到 Resources/K3203/Worker）：
        // 头 / 躯干 / 两条腿 / 两条手臂（手臂按袖口切成上臂 + 前臂带手两段，便于两段 IK 屈肘）。
        // 每段精灵以关节为轴心（RectTransform.pivot），姿态每帧按爬梯进度与步态相位重算。
        // 梯子本身没有配套美术图，仍用面板基础图元画出。

        // 梯子几何（现场设备面板局部坐标，面板 1512×764）
        const float LadderBaseX = 320f, LadderBaseY = 700f;   // 梯脚（落在地面线）
        const float LadderTopX = 417f, LadderTopY = 140f;     // 梯顶（靠左电杆）
        const float LadderWidth = 54f;
        const float RailInset = 7f;                            // 梯梁中心距梯子左右边
        const float RailX = LadderWidth * 0.5f - RailInset;   // 梯梁离梯子中线的横向距离（20）
        const float ClimberHipGround = 496f;                  // 站地面时髋部到梯顶的沿梯距离（脚底正好落到梯脚）
        const float ClimberHipTop = 104f;                     // 到杆顶时髋部到梯顶的沿梯距离（手能探到梯顶横档）
        const float ClimbSeconds = 3.0f;                      // 从地面爬到杆顶（或反向）的时长
        const float ClimbStride = 78f;                        // 一个手脚周期沿梯前进的距离（像素）

        // ---------- 电工部件素材参数（像素坐标为各部件精灵矩形内、左上原点）
        const float ArtScale = 0.053f;                        // 素材像素 → 面板像素（整人约 148px 高）
        const float ArmUpperLen = 715f * ArtScale;            // 肩 → 袖口（肘）
        const float ArmLowerLen = 405f * ArtScale;            // 袖口（肘） → 掌心握点

        // 躯干：精灵 641×648，腰（髋）轴心 (320,633)，颈根 (329,23)，左右肩窝 (129,118)/(529,118)
        const float TorsoW = 641f, TorsoH = 648f, TorsoJX = 320f, TorsoJY = 633f;
        const float NeckDx = 9f * ArtScale, NeckDy = 610f * ArtScale;
        const float ShoulderLX = -191f * ArtScale, ShoulderRX = 209f * ArtScale, ShoulderY = 515f * ArtScale;
        // 头：精灵 623×744，颈轴心 (266,713)
        const float HeadW = 623f, HeadH = 744f, HeadJX = 266f, HeadJY = 713f;
        // 腿：精灵 486×1501，髋轴心：左（裤袋朝内那条）(261,22)，右 (201,22)
        const float LegW = 486f, LegH = 1501f, LegJLX = 261f, LegJLY = 22f, LegJRX = 201f, LegJRY = 22f;
        const float HipLX = -7.5f, HipRX = 7.5f, HipLY = 5f;

        protected float climbT;        // 0 = 梯脚地面，1 = 杆顶
        protected float climbPhase;    // 步态相位（周期）
        protected float climbIdle;     // 静止计时（呼吸 / 微晃）
        protected float climbGait;     // 步态强度 0..1（停下时平滑收势）
        protected bool climbMoving;

        RectTransform ladderRt, climberRig;
        float climberTilt;             // 梯子倾角（整人随梯子一起倾斜，手脚才能顺着梯梁走）

        /// <summary>人物的一段素材：RectTransform + 关节在精灵矩形里的像素坐标 + 素材自身朝向。</summary>
        class ArtPart
        {
            public RectTransform rt;
            public Vector2 joint;
            public float baseAngle;
        }

        ArtPart artTorso, artHead, artLegL, artLegR, artArmLUp, artArmLLow, artArmRUp, artArmRLow;

        /// <summary>进入阶段 7 或重开时按当前操作步数一次性摆好电工位置（调试跳步不播动画）。</summary>
        void SnapClimberForStage()
        {
            ladderRt = null;
            climberRig = null;
            climbMoving = false;
            climbIdle = 0f;
            climbT = ClimberNeedsTop(opStep) ? 1f : 0f;
            climbPhase = 0f;
            climbGait = 0f;
        }

        void ResetClimberState()
        {
            climbT = 0f;
            climbPhase = 0f;
            climbIdle = 0f;
            climbGait = 0f;
            climbMoving = false;
            ladderRt = null;
            climberRig = null;
        }

        protected override void TickOperate(float dt)
        {
            if (UsesClimber) TickClimber(dt);
        }

        void TickClimber(float dt)
        {
            if (dt <= 0f) return;
            climbIdle += dt;

            // 进入需要杆上作业的步骤才开始上杆，该步做完（opStep 前进）立刻下杆
            float want = ClimberNeedsTop(opStep) ? 1f : 0f;
            float prev = climbT;
            climbMoving = false;
            if (climbT < want)
            {
                climbT = Mathf.Min(want, climbT + dt / ClimbSeconds);
                climbMoving = true;
            }
            else if (climbT > want)
            {
                climbT = Mathf.Max(want, climbT - dt / ClimbSeconds);
                climbMoving = true;
            }
            if (climbMoving)
            {
                float span = ClimberHipGround - ClimberHipTop;
                float ds = (climbT - prev) * span;    // 沿梯移动的像素（向上为正、向下为负）
                climbPhase += ds / ClimbStride;
            }
            climbGait = Mathf.MoveTowards(climbGait, climbMoving ? 1f : 0f, dt * 6f);

            if (prev < 1f && climbT >= 1f) Toast("电工已沿梯子爬到杆顶 ✓", ToastKind.Good, 1.5f);
            else if (prev > 0f && climbT <= 0f) Toast("电工已下到地面", ToastKind.Info, 1.2f);

            ApplyClimberPose();
        }

        /// <summary>在“现场设备”面板里画梯子与爬梯电工（构建阶段 7 时调用）。</summary>
        void BuildClimber(Transform scene)
        {
            // ---------- 梯子（倾斜靠在左电杆上）
            float dx = LadderTopX - LadderBaseX, dy = LadderTopY - LadderBaseY;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            float tilt = -Mathf.Atan2(dx, -dy) * Mathf.Rad2Deg;   // 顺时针为正（梯顶偏向右电杆）
            climberTilt = tilt;
            ladderRt = AtC(scene, "梯子", (LadderBaseX + LadderTopX) * 0.5f, (LadderBaseY + LadderTopY) * 0.5f, LadderWidth, len);
            ladderRt.localEulerAngles = new Vector3(0f, 0f, tilt);

            float railL = RailInset, railR = LadderWidth - RailInset;
            Line(ladderRt, "左梯梁", railL, 0f, railL, len, 7.5f, LadderRail);
            Line(ladderRt, "右梯梁", railR, 0f, railR, len, 7.5f, LadderRail);
            int rungIdx = 0;
            for (float y = 26f; y < len - 14f; y += 30f)
                Line(ladderRt, "横档" + (rungIdx++), railL, y, railR, y, 5.5f, LadderRung);
            RoundBox(ladderRt, "梯脚左", railL - 4.5f, len - 15f, 9f, 15f, LadderCap, 3f);
            RoundBox(ladderRt, "梯脚右", railR - 4.5f, len - 15f, 9f, 15f, LadderCap, 3f);
            RoundBox(ladderRt, "梯顶左", railL - 4f, 0f, 8f, 12f, LadderCap, 3f);
            RoundBox(ladderRt, "梯顶右", railR - 4f, 0f, 8f, 12f, LadderCap, 3f);

            // ---------- 电工（分层素材拼成的骨骼人，背对镜头沿梯攀爬）
            climberRig = At(scene, "爬梯电工", 0f, 0f, 0f, 0f);

            // 腿（画在躯干后面）
            artLegL = AddLimb(climberRig, "左腿", "K32Shared/Worker/worker_leg_near", LegW, LegH, LegJLX, LegJLY, LegJLX, LegJLY);
            artLegR = AddLimb(climberRig, "右腿", "K32Shared/Worker/worker_leg_far", LegW, LegH, LegJRX, LegJRY, LegJRX, LegJRY);
            // 躯干
            artTorso = AddLimb(climberRig, "躯干", "K32Shared/Worker/worker_torso", TorsoW, TorsoH, TorsoJX, TorsoJY, TorsoJX, TorsoJY);
            // 头
            artHead = AddLimb(climberRig, "头", "K32Shared/Worker/worker_head", HeadW, HeadH, HeadJX, HeadJY, HeadJX, HeadJY);
            // 手臂：上臂（肩→袖口）+ 前臂带手（袖口→掌心）
            artArmLUp = AddLimb(climberRig, "左上臂", "K32Shared/Worker/worker_arm_l_upper", 789f, 493f, 720f, 242f, 5f, 244f);
            artArmLLow = AddLimb(climberRig, "左前臂", "K32Shared/Worker/worker_arm_l_lower", 804f, 465f, 699f, 243f, 294f, 238f);
            artArmRUp = AddLimb(climberRig, "右上臂", "K32Shared/Worker/worker_arm_r_upper", 789f, 493f, 69f, 242f, 784f, 244f);
            artArmRLow = AddLimb(climberRig, "右前臂", "K32Shared/Worker/worker_arm_r_lower", 804f, 465f, 105f, 243f, 510f, 238f);

            ApplyClimberPose();
        }

        static readonly Color LadderRail = Hex("#E7A83A");
        static readonly Color LadderRung = Hex("#A9701C");
        static readonly Color LadderCap = Hex("#39424D");

        /// <summary>按素材建一段精灵：轴心放在关节像素 (jx,jy) 上，xt/yt 为另一端（肘或掌心）用于求素材原始朝向。</summary>
        ArtPart AddLimb(Transform parent, string name, string res, float w, float h, float jx, float jy, float xt, float yt)
        {
            var rt = At(parent, name, 0f, 0f, w * ArtScale, h * ArtScale);
            rt.pivot = new Vector2(jx / w, 1f - jy / h);
            rt.anchoredPosition = Vector2.zero;
            var img = ImageOf(rt, Load(res), Color.white);
            img.preserveAspect = false;
            img.raycastTarget = false;
            return new ArtPart
            {
                rt = rt,
                joint = new Vector2(jx, jy),
                // 素材像素 y 向下，换到人物局部（y 向上）求原始朝向角
                baseAngle = Mathf.Atan2(-(yt - jy), xt - jx) * Mathf.Rad2Deg
            };
        }

        /// <summary>把肢体摆到：关节在 localPos，朝向 pointAt（人物局部坐标，y 向上）。</summary>
        static void PlaceLimb(ArtPart part, Vector2 localPos, Vector2 pointAt)
        {
            if (part == null || part.rt == null) return;
            part.rt.anchoredPosition = localPos;
            float ang = Mathf.Atan2(pointAt.y - localPos.y, pointAt.x - localPos.x) * Mathf.Rad2Deg;
            part.rt.localEulerAngles = new Vector3(0f, 0f, ang - part.baseAngle);
        }

        /// <summary>两段骨骼求关节位置：把 root→target 够不到的/够得近的部分夹紧后，按偏好选一侧解（scoreX/scoreY 越大越优先）。</summary>
        static Vector2 SolveTwoBone(Vector2 root, Vector2 target, float a, float b, float scoreX, float scoreY)
        {
            Vector2 d = target - root;
            float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + 0.05f, a + b - 0.05f);
            Vector2 dir = d.sqrMagnitude > 0.0001f ? d.normalized : new Vector2(0f, -1f);
            float cosA = Mathf.Clamp((a * a + dist * dist - b * b) / (2f * a * dist), -1f, 1f);
            float baseAng = Mathf.Atan2(dir.y, dir.x);
            float off = Mathf.Acos(cosA);
            Vector2 j1 = root + new Vector2(Mathf.Cos(baseAng + off), Mathf.Sin(baseAng + off)) * a;
            Vector2 j2 = root + new Vector2(Mathf.Cos(baseAng - off), Mathf.Sin(baseAng - off)) * a;
            return (j1.x * scoreX + j1.y * scoreY) >= (j2.x * scoreX + j2.y * scoreY) ? j1 : j2;
        }

        static Vector2 Rot2(Vector2 v, float deg)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>按当前 climbT / climbPhase 摆出电工的姿态（每帧与重建时调用）。</summary>
        void ApplyClimberPose()
        {
            if (climberRig == null) return;

            // 髋部沿梯子滑动的面板位置（随梯倾斜的整人姿态里，髋在梯子中线上）
            float t = Mathf.Clamp01(climbT);
            float s = Mathf.Lerp(ClimberHipGround, ClimberHipTop, t);
            Vector2 top = new Vector2(LadderTopX, LadderTopY);
            Vector2 uUp = (top - new Vector2(LadderBaseX, LadderBaseY)).normalized;   // 面板坐标（y 向下）里的沿梯向上

            float gait = Mathf.Clamp01(climbGait);
            float ang = climbPhase * 2f * Mathf.PI;
            float cos = Mathf.Cos(ang);
            float breathe = Mathf.Sin(climbIdle * 1.8f);

            float bob = 1.6f * Mathf.Sin(2f * ang) * gait + 0.4f * breathe;
            float sway = 2.0f * Mathf.Sin(ang) * gait + 0.7f * breathe;

            Vector2 hip = top - uUp * (s - bob);
            climberRig.anchoredPosition = new Vector2(hip.x, -hip.y);
            climberRig.localEulerAngles = new Vector3(0f, 0f, climberTilt + sway);

            // 躯干：绕腰微微前倾 + 呼吸；头跟着躯干并带一点点头
            float torsoRot = -0.35f * sway + 0.7f * breathe;
            if (artTorso != null)
            {
                artTorso.rt.anchoredPosition = Vector2.zero;
                artTorso.rt.localEulerAngles = new Vector3(0f, 0f, torsoRot);
            }
            Vector2 neck = Rot2(new Vector2(NeckDx, NeckDy), torsoRot);
            if (artHead != null)
            {
                artHead.rt.anchoredPosition = neck;
                artHead.rt.localEulerAngles = new Vector3(0f, 0f, torsoRot * 0.6f + 1.2f * Mathf.Sin(climbIdle * 1.3f + 0.6f));
            }

            // ---------- 双臂：掌心抓在两侧梯梁上，沿梯一上一下交替（右手上探时左手在下拉）
            float aL = Mathf.Lerp(84f, 80f + 11f * cos, gait);
            float aR = Mathf.Lerp(84f, 80f - 11f * cos, gait);
            Vector2 shL = Rot2(new Vector2(ShoulderLX, ShoulderY), torsoRot);
            Vector2 shR = Rot2(new Vector2(ShoulderRX, ShoulderY), torsoRot);
            Vector2 tgtL = new Vector2(-RailX, aL), tgtR = new Vector2(RailX, aR);

            Vector2 elL = SolveTwoBone(shL, tgtL, ArmUpperLen, ArmLowerLen, -0.3f, -1f);
            Vector2 elR = SolveTwoBone(shR, tgtR, ArmUpperLen, ArmLowerLen, 0.3f, -1f);
            Vector2 gripL = elL + (tgtL - elL).normalized * ArmLowerLen;
            Vector2 gripR = elR + (tgtR - elR).normalized * ArmLowerLen;

            PlaceLimb(artArmLUp, shL, elL);
            PlaceLimb(artArmLLow, elL, gripL);
            PlaceLimb(artArmRUp, shR, elR);
            PlaceLimb(artArmRLow, elR, gripR);

            // ---------- 双腿：踩横档交替抬步（抬腿时向外撇一点、略缩短表现屈膝）
            float liftR = gait * Mathf.Max(0f, cos);
            float liftL = gait * Mathf.Max(0f, -cos);
            PlaceLeg(artLegL, new Vector2(HipLX, HipLY), -2.8f - 7f * liftL, liftL);
            PlaceLeg(artLegR, new Vector2(HipRX, HipLY), 2.8f + 7f * liftR, liftR);
        }

        static void PlaceLeg(ArtPart leg, Vector2 hipLocal, float rotZ, float lift)
        {
            if (leg == null || leg.rt == null) return;
            leg.rt.anchoredPosition = hipLocal;
            leg.rt.localEulerAngles = new Vector3(0f, 0f, rotZ);
            leg.rt.localScale = new Vector3(1f + 0.03f * lift, 1f - 0.11f * lift, 1f);
        }
    }
}
