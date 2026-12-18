using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PowerBox
{
    public partial class PowerBoxLevel
    {
        // =====================================================================
        //  判定与重置
        // =====================================================================
        /// <summary>槽位/器件种类的中文短名（错序提示用）。</summary>
        static string SlotKindName(int kind)
        {
            switch (kind)
            {
                case 0: return "2P断路器";
                case 1: return "浪涌保护器";
                case 2: return "漏电保护器";
                case 3: return "1P断路器";
                default: return "器件";
            }
        }

        void Evaluate()
        {
            int count = 0;
            bool correct = true;
            for (int s = 0; s < 6; s++)
            {
                Part q = slotParts[s];
                if (q == null) { correct = false; continue; }
                count++;
                if (q.kind != SlotTargetKind[s]) correct = false;
            }

            if (count == 6 && correct)
            {
                if (!success) ShowToast("排列正确！配电箱断路器安装完成", ToastGood, 4.5f);
                success = true;
                progressText.text = "已安装 6 / 6 · 完成";
                progressText.color = Hex("#16A34A");
                if (!wiringReady) BeginWiring();
            }
            else if (count == 6)
            {
                success = false;
                // 明确说出哪几个位置放错了、该放什么，避免只提示“顺序不一致”让人不知道从哪下手
                string wrong = "";
                int wrongCount = 0;
                for (int s = 0; s < 6; s++)
                {
                    Part q = slotParts[s];
                    if (q == null || q.kind == SlotTargetKind[s]) continue;
                    wrongCount++;
                    if (wrongCount <= 3)
                        wrong += (wrong.Length > 0 ? "、" : "") + "第" + (s + 1) + "位应放" + SlotKindName(SlotTargetKind[s]);
                }
                ShowToast("顺序和电路图不一致：" + wrong + "（把器件拖到对方槽位即可互换）", ToastWarn, 5.5f);
                progressText.text = "已安装 6 / 6 · 顺序不对";
                progressText.color = Hex("#D97706");
            }
            else
            {
                success = false;
                progressText.text = "已安装 " + count + " / 6";
                progressText.color = AccentBlue;
            }
        }

        void OnResetClicked()
        {
            HideDoneOverlay();
            dragging = null;
            success = false;
            for (int s = 0; s < 6; s++) slotParts[s] = null;
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                p.slot = -1;
                p.dragOriginSlot = -1;
                p.sr.sortingOrder = 20;
                if (p.shadow != null) p.shadow.sortingOrder = 14;
                p.tested = false;
                p.testsDone = 0;
                p.pair0 = 0;
                p.pair1 = 0;
                p.breakerOn = true;
                UpdateBreakerLabel(p);
                if (p.badge != null) p.badge.enabled = false;
                MoveTo(p, p.home, p.homeRot, 1f, 0.28f, i * 0.025f);
            }
            progressText.text = "已安装 0 / 6";
            progressText.color = AccentBlue;
            toastTimer = 0f;
            if (dmm != null) dmm.ResetAll();
            dmmContact = 0;
            dmmTarget = null;
            dmmLooseTarget = null;
            dmmPortA = dmmPortB = -1;
            dmmGearWarned = false;
            StopBeep();
            EndWiring();
            if (mobileUi) CloseAllDrawers();
        }

        void ShowToast(string msg, Color bg, float dur = 3.0f)
        {
            if (toastText == null) return;
            toastText.text = msg;
            toastImg.color = bg;
            toastTimer = dur;
        }

        void UpdateToast(float dt)
        {
            if (toastGroup == null) return;
            if (toastTimer > 0f) toastTimer -= dt;
            float target = toastTimer > 0f ? 1f : 0f;
            toastAlpha = Mathf.MoveTowards(toastAlpha, target, dt * 5f);
            toastGroup.alpha = toastAlpha;
        }
    }
}
