using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>选关：两张关卡卡片。关卡里的「选关」按钮回到这里。</summary>
internal sealed class BandageMenu
{
    readonly GameObject hud;
    readonly Text title, hint, head0, head1, body0, body1, exitLabel;
    readonly RectTransform card0, card1, exitBtn;
    readonly Color ink = new Color(0.075f, 0.14f, 0.19f, 0.96f), mint = new Color(0.46f, 0.96f, 0.79f);
    int command;

    public Action<int> OnPick;
    public bool Visible { get { return hud.activeSelf; } }

    public BandageMenu(Transform parent, Font font)
    {
        hud = BandageHud.Canvas("选关", 78);
        var mask = BandageHud.Box(hud.transform, "遮罩", new Color(0.03f, 0.06f, 0.09f, 0.66f));
        mask.anchorMin = Vector2.zero; mask.anchorMax = Vector2.one;
        mask.offsetMin = Vector2.zero; mask.offsetMax = Vector2.zero;

        title = BandageHud.Label(BandageHud.Box(hud.transform, "标题", ink), font, "野外急救  /  包扎训练", TextAnchor.MiddleCenter);
        hint = BandageHud.Label(BandageHud.Box(hud.transform, "提示", ink), font, "点一下卡片进入关卡 · 右上角「选关」回到这里，「退出选关」直接回大厅", TextAnchor.MiddleCenter);

        card0 = Card(font, "第一关", out head0, out body0);
        card1 = Card(font, "第二关", out head1, out body1);
        head0.text = "01   螺旋反折"; body0.text = "前臂 · 每圈反折一次";
        head1.text = "02   8 字包扎"; body1.text = "手部 · 腕两圈 + 手背 8 字";

        exitBtn = BandageHud.Box(hud.transform, "退出选关", ink);
        exitLabel = BandageHud.Label(exitBtn, font, "退出到选关大厅", TextAnchor.MiddleCenter);
        exitLabel.color = mint;

        Show(false);
    }

    RectTransform Card(Font font, string name, out Text head, out Text body)
    {
        var panel = BandageHud.Box(hud.transform, name, ink);
        head = BandageHud.Label(panel, font, "", TextAnchor.MiddleCenter);
        body = BandageHud.Label(panel, font, "", TextAnchor.MiddleCenter);
        body.color = mint;
        return panel;
    }

    public void Show(bool visible)
    {
        hud.SetActive(visible);
        command = 0;
        if (visible) Layout();
    }

    /// <summary>宿主销毁时跟着销毁画布：画布是根对象，不清理就会变成关不掉的浮层。</summary>
    public void Dispose()
    {
        if (hud != null) UnityEngine.Object.Destroy(hud);
    }

    public void Input(BandagePointer.State s)
    {
        if (!hud.activeSelf) return;
        Layout();
        if (s.pressed) command = BandageHud.Hit(card0, s.position) ? 1 : BandageHud.Hit(card1, s.position) ? 2 : BandageHud.Hit(exitBtn, s.position) ? 3 : 0;
        if (!s.released || command == 0) return;
        int c = command; command = 0;
        if (c == 3) { if (BandageHud.Hit(exitBtn, s.position)) LevelExit.ToLevelSelect(); return; }
        if (OnPick == null) return;
        if (c == 1 && BandageHud.Hit(card0, s.position)) OnPick(0);
        else if (c == 2 && BandageHud.Hit(card1, s.position)) OnPick(1);
    }

    void Layout()
    {
        float w = Screen.width, h = Screen.height, u = Mathf.Min(w / 860f, h / 460f);
        // 上限也跟着 u 放大：只写 310 的话，编辑器 860 宽下占 36%，2340 的真机上只剩 13%，卡片缩成中间一小块
        float cw = Mathf.Min(310f * u, w * 0.40f), ch = Mathf.Min(158f * u, h * 0.44f), gap = 16f * u;
        float y = h * 0.46f;
        BandageHud.Fit(title, w * 0.5f, h * 0.74f, 420f * u, 42f * u, 26f * u);
        BandageHud.Fit(hint, w * 0.5f, h * 0.20f, 520f * u, 26f * u, 13f * u);
        BandageHud.Fit(exitLabel, w * 0.5f, h * 0.09f, 240f * u, 40f * u, 15f * u);
        BandageHud.Place(card0, new Vector2(w * 0.5f - cw * 0.5f - gap, y), cw, ch);
        BandageHud.Place(card1, new Vector2(w * 0.5f + cw * 0.5f + gap, y), cw, ch);
        BandageHud.Center((RectTransform)head0.transform, new Vector2(0f, ch * 0.16f), cw - 20f, ch * 0.34f);
        BandageHud.Center((RectTransform)body0.transform, new Vector2(0f, -ch * 0.18f), cw - 20f, ch * 0.28f);
        BandageHud.Center((RectTransform)head1.transform, new Vector2(0f, ch * 0.16f), cw - 20f, ch * 0.34f);
        BandageHud.Center((RectTransform)body1.transform, new Vector2(0f, -ch * 0.18f), cw - 20f, ch * 0.28f);
    }
}
