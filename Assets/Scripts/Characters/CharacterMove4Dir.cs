using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 人物四向走动控制器：WASD / 方向键 控制上、下、左、右移动。
/// 自动判断平面（透视相机走 XZ 地面，正交相机走 XY 屏幕平面），
/// 可把人物限制在相机画面内、相机跟随、并驱动走路动画。
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("电工实训/人物四向走动")]
public class CharacterMove4Dir : MonoBehaviour
{
    public enum MovePlane
    {
        /// <summary>透视相机按 XZ 地面走，正交相机按 XY 屏幕平面走</summary>
        Auto,
        /// <summary>沿 X/Z 地面走动（3D 场景）</summary>
        GroundXZ,
        /// <summary>沿 X/Y 屏幕平面走动（2D 场景）</summary>
        ScreenXY
    }

    public enum FacingMode
    {
        Auto,
        /// <summary>转身朝向移动方向（3D 模型用）</summary>
        TurnToMove,
        /// <summary>左右翻转（2D 精灵用）</summary>
        Mirror,
        None
    }

    [Header("移动")]
    [Tooltip("最大移动速度（米/秒）")]
    public float moveSpeed = 1.5f;
    [Tooltip("加速度，越大起步停步越干脆")]
    public float acceleration = 10f;
    [Tooltip("移动平面：Auto 会按相机类型自动判断")]
    public MovePlane plane = MovePlane.Auto;

    [Header("朝向")]
    public FacingMode facing = FacingMode.Auto;
    [Tooltip("转身速度（度/秒）")]
    public float turnSpeed = 1200f;
    [Tooltip("模型朝向补偿：默认 0 表示模型正面朝 +Z。如果人物倒着走，把它改成 180")]
    public float facingYawOffset = 0f;

    [Header("转弯")]
    [Tooltip("改变方向时先播转身动画，转完再走")]
    public bool useTurnAnimation = false;
    [Tooltip("向左转用的动画状态名")]
    public string turnLeftState = "TurnLeft";
    [Tooltip("向右转用的动画状态名")]
    public string turnRightState = "TurnRight";
    [Tooltip("方向变化超过这个角度才播转身动画")]
    public float turnTriggerAngle = 45f;
    [Tooltip("转身动画自身转过的角度（默认 90）。动画只播一遍，差额角度由脚本在同一段时间里补足")]
    public float turnClipAngle = 90f;
    [Tooltip("一段转身动画的时长（秒），0 = 用片段原速")]
    public float turnClipDuration = 3.0f;

    [Header("活动范围")]
    [Tooltip("按地面范围限制活动，能走满整块地面；相机跟随时比“限制在画面内”合理得多")]
    public bool clampToGround = true;
    [Tooltip("离地面边缘留出的距离（米）")]
    public float groundMargin = 0.8f;
    [Tooltip("地面物体，留空则自动找场景里名为“地面”的物体")]
    public Transform ground;

    [Header("画面限制")]
    [Tooltip("把人物限制在当前相机画面内（相机会跟随时建议关闭，否则走两步就顶到画面边）")]
    public bool clampToView = false;
    [Range(0.02f, 0.45f)]
    [Tooltip("画面边缘留白（视口比例）")]
    public float viewPadding = 0.10f;

    [Header("相机跟随")]
    public bool followCamera = true;
    [Tooltip("跟随平滑系数，越大越紧")]
    public float followSmooth = 6f;
    [Tooltip("第一人称：把相机放到人物眼睛位置，并隐藏人物网格")]
    public bool firstPerson = true;
    [Tooltip("眼睛所在的骨骼名（默认 head）")]
    public string eyeBoneName = "head";
    [Tooltip("眼睛相对骨骼的局部偏移（前 / 上）")]
    public Vector2 eyeOffset = new Vector2(0.09f, 0.06f);
    [Tooltip("第一人称时是否隐藏自身网格，避免看到身体内部")]
    public bool hideSelfMesh = true;
    [Tooltip("按住拖动转视角的灵敏度（度/像素）")]
    public float lookSensitivity = 0.22f;
    [Tooltip("上下看的角度上限（度）")]
    public float pitchLimit = 70f;
    [Tooltip("滚轮调节视野（第一人称）")]
    public bool wheelFov = true;
    [Tooltip("视野范围（度）")]
    public float fovMin = 35f;
    public float fovMax = 85f;

    [Header("动画")]
    [Tooltip("留空会自动在子物体里找 Animator")]
    public Animator animator;
    [Tooltip("走路动画的状态名（一键配置生成的控制器里叫 Walk）")]
    public string walkStateName = "Walk";
    [Tooltip("停下时播放的站立动画状态名（留空则停在走路第0帧）")]
    public string idleStateName = "站立";
    [Tooltip("移动时播放走路动画，停下回到站立姿态")]
    public bool driveAnimation = true;
    [Tooltip("走路动画一个循环（左右各一步）对应的位移距离（米）。用来让脚步和实际速度同步，避免脚打滑")]
    public float walkCycleDistance = 1.4f;

    [Header("界面提示")]
    [Tooltip("左下角显示操作提示")]
    public bool showHint = true;

    // ------------------------------------------------------------------ 运行时
    Vector3 _velocity;
    Vector3 _baseScale = Vector3.one;
    Camera _cam;
    bool _groundPlane;
    bool _mirror;
    bool _wasMoving;
    bool _initialized;

    // 转弯过程（一遍动画 + 脚本补足剩余角度）
    bool _turning;
    float _turnTimer;
    float _turnDuration;
    float _turnAnimSpeed = 1f;
    float _turnStartYaw;
    float _turnExtraYaw;
    float _turnTargetYaw;
    Vector3 _camOffset;
    bool _camOffsetReady;
    Transform _eyeBone;
    Renderer[] _selfRenderers;
    float _lookPitch;
    bool _looking;
    Vector2 _lastLookPos;
    float _baseFov = 60f;
    Bounds _groundBounds;
    bool _hasGroundBounds;
    float _hintAlpha = 1f;
    GUIStyle _hintStyle;

    void Awake()
    {
        _baseScale = transform.localScale;
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        _cam = Camera.main;
        CacheGroundBounds();

        // 第一人称：定位眼睛骨骼、缓存自身网格（用于隐藏）
        if (!string.IsNullOrEmpty(eyeBoneName))
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == eyeBoneName) { _eyeBone = t; break; }
        }
        if (_eyeBone == null && animator != null)
            _eyeBone = animator.GetBoneTransform(HumanBodyBones.Head);
        _selfRenderers = GetComponentsInChildren<Renderer>(true);
        ApplySelfVisibility();
        if (_cam != null) _baseFov = _cam.fieldOfView;

        _groundPlane = plane == MovePlane.Auto
            ? (_cam != null && !_cam.orthographic)
            : plane == MovePlane.GroundXZ;

        _mirror = facing == FacingMode.Auto
            ? GetComponentInChildren<SpriteRenderer>(true) != null
            : facing == FacingMode.Mirror;

        if (followCamera && _cam != null)
        {
            _camOffset = _cam.transform.position - transform.position;
            _camOffsetReady = true;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;

        // 第一人称：拖动转视角 / 滚轮调视野，先把视角更新掉，移动方向才跟得上
        if (firstPerson) HandleLook();

        // 转身阶段：原地转，转完再走
        if (_turning)
        {
            TickTurn(dt);
            FollowCamera(dt);
            return;
        }

        Vector2 input = ReadMoveInput();
        Vector3 dir = ToWorldDirection(input);

        // 方向变化较大时先转身
        if (input.sqrMagnitude > 0.01f && TryBeginTurn(dir))
        {
            FollowCamera(dt);
            return;
        }

        Vector3 targetVelocity = dir * moveSpeed;
        _velocity = Vector3.MoveTowards(_velocity, targetVelocity, acceleration * dt);

        if (_velocity.sqrMagnitude > 0f)
            transform.position += _velocity * dt;

        ClampInsideView();
        ClampInsideGround();
        ApplyFacing(dir, dt);
        DriveAnimation();
        FollowCamera(dt);

        if (showHint && _hintAlpha > 0f && input.sqrMagnitude > 0.01f)
            _hintAlpha = Mathf.Max(0f, _hintAlpha - dt * 0.8f);
    }

    /// <summary>上下左右移动输入（WASD / 方向键），长度已归一化。</summary>
    static Vector2 ReadMoveInput()
    {
        float x = 0f;
        float y = 0f;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Mathf.Approximately(x, 0f) && Mathf.Approximately(y, 0f))
        {
            x = Input.GetAxisRaw("Horizontal");
            y = Input.GetAxisRaw("Vertical");
        }
#endif

        Vector2 v = new Vector2(x, y);
        if (v.sqrMagnitude > 1f) v.Normalize();
        return v;
    }

    /// <summary>把二维输入换算成世界方向：第一人称按视角走，其余按地面 X/Z 或屏幕 X/Y。</summary>
    Vector3 ToWorldDirection(Vector2 input)
    {
        // 第一人称：W 永远朝“看的方向”走，拖动转过视角后方向也跟着变
        if (firstPerson && _cam != null)
        {
            Vector3 fwd = _cam.transform.forward;
            Vector3 right = _cam.transform.right;
            fwd.y = 0f;
            right.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;

            Vector3 v = fwd.normalized * input.y + right.normalized * input.x;
            if (v.sqrMagnitude > 1f) v.Normalize();
            return v;
        }

        if (_groundPlane)
            return new Vector3(input.x, 0f, input.y);
        return new Vector3(input.x, input.y, 0f);
    }

    /// <summary>朝向移动方向；2D 精灵用左右翻转，3D 模型用转身。</summary>
    void ApplyFacing(Vector3 dir, float dt)
    {
        // 第一人称的朝向由拖动控制，不能被“朝移动方向转身”抢走，否则横向走会把视角甩过去
        if (firstPerson) return;
        if (facing == FacingMode.None) return;
        if (dir.sqrMagnitude < 0.0001f) return;

        if (_mirror)
        {
            if (Mathf.Abs(dir.x) > 0.01f)
            {
                float sign = Mathf.Sign(dir.x);
                Vector3 s = _baseScale;
                s.x = Mathf.Abs(_baseScale.x) * sign;
                transform.localScale = s;
            }
            return;
        }

        Quaternion target = Quaternion.Euler(0f, DesiredYaw(dir), 0f);
        Quaternion before = transform.rotation;
        transform.rotation = Quaternion.RotateTowards(before, target, turnSpeed * dt);

        // 速度方向按“朝向实际转过的角度”同步旋转：朝向转多少，移动方向就转多少，
        // 避免朝向已变、速度还是旧方向造成的横滑/鬼畜（用实际旋转量，不靠阈值硬切）
        if (_velocity.sqrMagnitude > 0.0001f)
        {
            float turnDeg = Quaternion.Angle(before, transform.rotation);
            if (turnDeg > 0.01f)
            {
                Vector3 axis = Vector3.up;
                float sign = Mathf.Sign(Vector3.Dot(
                    Vector3.Cross(before * Vector3.forward, transform.rotation * Vector3.forward), Vector3.up));
                _velocity = Quaternion.AngleAxis(turnDeg * (sign >= 0f ? 1f : -1f), axis) * _velocity;
            }
        }
    }

    /// <summary>把输入方向换成“希望的正面朝向”。</summary>
    Vector3 DesiredForward(Vector3 dir)
    {
        if (_groundPlane)
            return new Vector3(dir.x, 0f, dir.z);

        if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y))
            return new Vector3(Mathf.Sign(dir.x), 0f, 0f);          // 左右：侧面朝相机
        return new Vector3(0f, 0f, dir.y > 0f ? 1f : -1f);           // 上：背对相机；下：正对相机
    }

    /// <summary>期望的 transform Y 轴角度（已含模型朝向补偿）。</summary>
    float DesiredYaw(Vector3 dir)
    {
        Vector3 forward = DesiredForward(dir);
        return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg + facingYawOffset;
    }

    // ------------------------------------------------------------------ 转弯

    /// <summary>方向变化超过阈值时启动一次转身（只播一遍 TurnLeft / TurnRight）。</summary>
    bool TryBeginTurn(Vector3 dir)
    {
        // 第一人称靠拖动转视角，不播原地转身动画
        if (firstPerson) return false;
        if (!useTurnAnimation || _mirror) return false;
        if (facing == FacingMode.None) return false;
        if (animator == null || animator.runtimeAnimatorController == null) return false;
        if (dir.sqrMagnitude < 0.0001f) return false;

        float desiredYaw = DesiredYaw(dir);
        float currentYaw = transform.eulerAngles.y;
        float delta = Mathf.DeltaAngle(currentYaw, desiredYaw);
        if (Mathf.Abs(delta) <= turnTriggerAngle) return false;

        // 顺时针（+Y）往右转，逆时针往左转
        string stateName = delta > 0f ? turnRightState : turnLeftState;
        int hash = Animator.StringToHash(stateName);
        if (!animator.HasState(0, hash)) return false;

        // 动画只播一遍，它自身转过的角度之外的差额由脚本在同一段时间里补足
        float sign = Mathf.Sign(delta);
        float clipAngle = Mathf.Max(15f, Mathf.Abs(turnClipAngle));

        _turnStartYaw = currentYaw;
        _turnTargetYaw = desiredYaw;
        _turnExtraYaw = delta - sign * clipAngle;

        // 转身片段本身可能很长（这段是 4 秒的慢转身），按需要的时长提速播放
        float clipLength = ClipLength(stateName);
        _turnDuration = turnClipDuration > 0f ? turnClipDuration : clipLength;
        _turnAnimSpeed = _turnDuration > 0.01f ? Mathf.Clamp(clipLength / _turnDuration, 0.25f, 12f) : 1f;

        _turnTimer = 0f;
        _turning = true;
        _velocity = Vector3.zero;

        animator.speed = _turnAnimSpeed;
        animator.Play(hash, 0, 0f);
        return true;
    }

    /// <summary>转身计时：动画播一遍，同时把差额角度按同样的节奏补到 transform 上。</summary>
    void TickTurn(float dt)
    {
        _turnTimer += dt;

        float t = Mathf.Clamp01(_turnTimer / Mathf.Max(0.01f, _turnDuration));
        transform.rotation = Quaternion.Euler(0f, _turnStartYaw + _turnExtraYaw * t, 0f);

        if (_turnTimer < _turnDuration) return;

        transform.rotation = Quaternion.Euler(0f, _turnTargetYaw, 0f);
        _turning = false;
        _wasMoving = false;

            // 转完回到站立姿态，避免停在转身末帧
            PlayIdle();
    }

    /// <summary>取某个状态对应片段的长度，用来估算一遍转身的时长。</summary>
    float ClipLength(string stateName)
    {
        var rc = animator != null ? animator.runtimeAnimatorController : null;
        if (rc != null)
        {
            foreach (var c in rc.animationClips)
            {
                if (c == null) continue;
                if (c.name.IndexOf(stateName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return Mathf.Max(0.15f, c.length);
            }
        }
        return 0.4f;
    }

    /// <summary>取地面（默认场景里名为“地面”的物体）的世界包围盒，作为活动范围。</summary>
    void CacheGroundBounds()
    {
        if (!clampToGround) return;

        Renderer r = null;
        if (ground != null) r = ground.GetComponentInChildren<Renderer>(true);
        if (r == null)
        {
            var go = GameObject.Find("地面");
            if (go != null) r = go.GetComponentInChildren<Renderer>(true);
        }
        if (r == null) return;

        _groundBounds = r.bounds;
        _hasGroundBounds = true;
    }

    /// <summary>把人物限制在地面范围内，走满整块地面而不是走两步就顶到相机画面边。</summary>
    void ClampInsideGround()
    {
        if (!clampToGround || !_hasGroundBounds) return;

        Vector3 p = transform.position;
        float m = Mathf.Max(0f, groundMargin);
        float x = Mathf.Clamp(p.x, _groundBounds.min.x + m, _groundBounds.max.x - m);
        float z = Mathf.Clamp(p.z, _groundBounds.min.z + m, _groundBounds.max.z - m);
        if (Mathf.Approximately(x, p.x) && Mathf.Approximately(z, p.z)) return;

        p.x = x;
        p.z = z;
        transform.position = p;
    }

    /// <summary>把人物限制在相机画面内（按视口坐标夹取，透视/正交都适用）。</summary>
    void ClampInsideView()
    {
        if (!clampToView || _cam == null) return;

        Vector3 vp = _cam.WorldToViewportPoint(transform.position);
        if (vp.z < 0f) return;

        float pad = Mathf.Clamp(viewPadding, 0f, 0.45f);
        float cx = Mathf.Clamp(vp.x, pad, 1f - pad);
        float cy = Mathf.Clamp(vp.y, pad, 1f - pad);
        if (Mathf.Approximately(cx, vp.x) && Mathf.Approximately(cy, vp.y)) return;

        vp.x = cx;
        vp.y = cy;
        transform.position = _cam.ViewportToWorldPoint(vp);
    }

    /// <summary>移动时播放走路动画；停下时把动画停回第一帧，避免定格在迈步中间。</summary>
    void DriveAnimation()
    {
        if (!driveAnimation || animator == null) return;
        if (animator.runtimeAnimatorController == null) return;

        bool moving = _velocity.sqrMagnitude > 0.0025f;

        // 第一帧先站直：否则刚进场景时人物会停在走路第0帧
        if (!_initialized)
        {
            _initialized = true;
            PlayIdle();
            _wasMoving = false;
            return;
        }

        if (moving)
        {
            if (!_wasMoving)
            {
                animator.Play(ResolveStateHash(), 0, 0f);
                animator.speed = 1f;
            }

            // 播放倍速跟实际移动速度挂钩：起步慢就慢放、全速就原速，脚才不会在地上滑
            animator.speed = AnimSpeedFor(_velocity.magnitude);
        }
        else if (_wasMoving)
        {
            PlayIdle();
        }

        _wasMoving = moving;
    }

    /// <summary>按“一个走路循环走多远”把实际速度换算成动画播放倍速。</summary>
    float AnimSpeedFor(float speed)
    {
        float clipLen = Mathf.Max(0.05f, ClipLength(walkStateName));
        float natural = Mathf.Max(0.05f, walkCycleDistance) / clipLen;   // 原速播放时每秒走过多少米
        return Mathf.Clamp(speed / natural, 0.35f, 2.2f);
    }

    /// <summary>停下时回到站立姿态；控制器里没有站立状态则退回停在走路第0帧</summary>
    void PlayIdle()
    {
        if (animator == null) return;
        if (!string.IsNullOrEmpty(idleStateName))
        {
            int hash = Animator.StringToHash(idleStateName);
            if (animator.HasState(0, hash))
            {
                animator.Play(hash, 0, 0f);
                animator.speed = 1f;
                return;
            }
        }
        animator.Play(ResolveStateHash(), 0, 0f);
        animator.speed = 0f;
    }

    int _stateHash;

    int ResolveStateHash()
    {
        if (_stateHash != 0) return _stateHash;

        // 优先按状态名找走路状态，避免在转身过程中读到 TurnLeft 的 hash
        if (!string.IsNullOrEmpty(walkStateName))
        {
            int byName = Animator.StringToHash(walkStateName);
            if (animator != null && animator.HasState(0, byName))
            {
                _stateHash = byName;
                return _stateHash;
            }
        }

        if (animator != null)
            _stateHash = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;

        return _stateHash;
    }

    /// <summary>相机被外部（拖动/缩放）挪动后调用：把新位置记成跟随偏移，避免下一帧被平滑拉回去。</summary>
    public void RefreshCameraOffset()
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;

        _camOffset = _cam.transform.position - transform.position;
        _camOffsetReady = true;
    }

    /// <summary>第一人称视角：按住拖动 → 横向转身、纵向抬头低头；滚轮 → 调视野；F → 回正。</summary>
    void HandleLook()
    {
        if (PointerCompat.PressedThisFrame)
        {
            _looking = true;
            _lastLookPos = PointerCompat.Screen;
        }
        else if (!PointerCompat.Held)
        {
            _looking = false;
        }

        if (_looking && PointerCompat.Held)
        {
            Vector2 pos = PointerCompat.Screen;
            Vector2 delta = pos - _lastLookPos;
            _lastLookPos = pos;

            if (delta.sqrMagnitude > 0f)
            {
                // 往右拖 → 视角往右转（身体跟着转，相机始终看向人物前方）
                transform.Rotate(0f, delta.x * lookSensitivity, 0f, Space.World);
                // 往上拖 → 抬头
                _lookPitch = Mathf.Clamp(_lookPitch + delta.y * lookSensitivity, -pitchLimit, pitchLimit);
            }
        }

        if (wheelFov && _cam != null)
        {
            float scroll = 0f;
#if ENABLE_INPUT_SYSTEM
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null) scroll = mouse.scroll.ReadValue().y;
#else
            scroll = Input.mouseScrollDelta.y;
#endif
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float notches = Mathf.Clamp(scroll / 120f, -1f, 1f);
                _cam.fieldOfView = Mathf.Clamp(_cam.fieldOfView - notches * 4f, fovMin, fovMax);
            }
        }

#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool reset = kb != null && kb.fKey.wasPressedThisFrame;
#else
        bool reset = Input.GetKeyDown(KeyCode.F);
#endif
        if (reset) ResetLook();
    }

    /// <summary>视角回正：抬头角度归零、视野回到进场景时的值</summary>
    public void ResetLook()
    {
        _lookPitch = 0f;
        _looking = false;
        if (_cam != null && _baseFov > 0f) _cam.fieldOfView = _baseFov;
    }

    void FollowCamera(float dt)
    {
        if (!followCamera || _cam == null) return;

        if (firstPerson)
        {
            // 眼睛位置：骨骼点 + 沿人物前方的偏移 + 上方偏移
            Transform eye = _eyeBone != null ? _eyeBone : transform;
            Vector3 fwd = transform.forward;
            Vector3 pos = eye.position + fwd * eyeOffset.x + Vector3.up * eyeOffset.y;
            _cam.transform.position = pos;
            // 朝向人物前方（保持水平，不受走路动画的头部俯仰影响）
            Vector3 look = fwd;
            look.y = 0f;
            if (look.sqrMagnitude < 0.0001f) look = Vector3.forward;
            // 水平朝向人物前方，再叠加抬/低头
            _cam.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up) *
                                      Quaternion.Euler(-_lookPitch, 0f, 0f);
            return;
        }

        if (!_camOffsetReady)
        {
            _camOffset = _cam.transform.position - transform.position;
            _camOffsetReady = true;
        }

        Vector3 target = transform.position + _camOffset;
        _cam.transform.position = Vector3.Lerp(_cam.transform.position, target, 1f - Mathf.Exp(-followSmooth * dt));
    }

    /// <summary>第一人称时隐藏自身网格，避免相机看到身体内部</summary>
    void ApplySelfVisibility()
    {
        if (_selfRenderers == null) return;
        bool show = !(firstPerson && hideSelfMesh);
        foreach (var r in _selfRenderers)
            if (r != null) r.enabled = show;
    }

    void OnGUI()
    {
        if (!showHint || _hintAlpha <= 0.01f) return;

        if (_hintStyle == null)
        {
            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
        }

        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, _hintAlpha);
        string text = firstPerson
            ? "WASD / 方向键：走动　　按住拖动：转视角　　滚轮：视野　　F：回正"
            : "WASD / 方向键：走动　　按住拖动：平移视角　　滚轮：缩放　　F：回正视角";
        Vector2 size = _hintStyle.CalcSize(new GUIContent(text));
        Rect bg = new Rect(16f, Screen.height - size.y - 32f, size.x + 28f, size.y + 16f);
        GUI.color = new Color(0f, 0f, 0f, 0.45f * _hintAlpha);
        GUI.DrawTexture(bg, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, _hintAlpha);
        GUI.Label(new Rect(bg.x + 14f, bg.y + 8f, size.x, size.y), text, _hintStyle);
        GUI.color = old;
    }
}

/// <summary>运行期兜底：场景里出现“工人/人物/角色”模型但没挂控制器时，自动补上。</summary>
static class CharacterMove4DirBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Attach()
    {
        var renderers = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude);
        foreach (var smr in renderers)
        {
            if (smr == null) continue;

            Transform root = smr.transform;
            while (root.parent != null) root = root.parent;
            if (root.GetComponent<CharacterMove4Dir>() != null) continue;

            string n = root.name;
            if (n.IndexOf("工人", System.StringComparison.Ordinal) < 0 &&
                n.IndexOf("人物", System.StringComparison.Ordinal) < 0 &&
                n.IndexOf("角色", System.StringComparison.Ordinal) < 0) continue;

            var move = root.gameObject.AddComponent<CharacterMove4Dir>();
            move.facingYawOffset = 0f;
            Debug.Log("[人物走动] 已自动为 " + n + " 挂上四向走动（WASD / 方向键）");
        }
    }
}
