using System;
using UnityEngine;
using Verse;

namespace RimDigitalLife
{
    public class ReminderDialog : Window
    {
        private const float AutoCloseSeconds = 10f;
        private const float ScreenMargin = 16f;
        private const float TopOffset = 110f;

        private string title;
        private string message;
        private bool autoClose;
        private DateTime autoCloseDeadlineUtc;

        public override Vector2 InitialSize => new Vector2(440f, autoClose ? 292f : 260f);

        public ReminderDialog(string title, string message, bool pauseGame, bool autoClose)
        {
            this.title = title;
            this.message = message;
            this.autoClose = autoClose;
            this.forcePause = pauseGame;
            this.closeOnCancel = true;
            this.closeOnAccept = true;
            this.doCloseX = true;
            this.absorbInputAroundWindow = true;
        }

        protected override void SetInitialSizeAndPosition()
        {
            Vector2 size = InitialSize;
            float x = Mathf.Max(0f, UI.screenWidth - size.x - ScreenMargin);
            float y = Mathf.Min(TopOffset, Mathf.Max(0f, UI.screenHeight - size.y - ScreenMargin));
            windowRect = new Rect(x, y, size.x, size.y).Rounded();
        }

        public override void PostOpen()
        {
            base.PostOpen();
            if (autoClose)
            {
                autoCloseDeadlineUtc = DateTime.UtcNow.AddSeconds(AutoCloseSeconds);
            }
        }

        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if (autoClose && DateTime.UtcNow >= autoCloseDeadlineUtc)
            {
                Close();
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            float curY = 0f;

            // 标题
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(new Rect(0f, curY, inRect.width, 40f), title);
            curY += 50f;

            // 正文（如"该补充水分了！"）
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(new Rect(0f, curY, inRect.width, 60f), message);
            curY += 80f;

            // 底部"该提示由..."小字（比正文更小）
            // 注意：GenText.WordWrapAt 内部会把全局字体切到 Medium，必须在它之后重新设回 Tiny
            string footer = "RDL_Reminder_Footer".Translate().ToString();
            string wrappedFooter = GenText.WordWrapAt(footer, inRect.width - 20f);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            float footerHeight = Text.CalcHeight(wrappedFooter, inRect.width - 20f);
            Widgets.Label(new Rect(0f, curY, inRect.width, footerHeight), wrappedFooter);

            // "知道了"按钮：显示在最底部
            float buttonWidth = 120f;
            float buttonHeight = 40f;
            float buttonX = (inRect.width - buttonWidth) / 2f;
            float buttonY = inRect.height - buttonHeight - 12f;

            if (autoClose)
            {
                int secondsLeft = Mathf.Max(0, Mathf.CeilToInt((float)(autoCloseDeadlineUtc - DateTime.UtcNow).TotalSeconds));
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.75f);
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(new Rect(0f, buttonY - 24f, inRect.width, 20f), "RDL_Reminder_AutoClose".Translate(secondsLeft));
                GUI.color = oldColor;
            }

            if (Widgets.ButtonText(new Rect(buttonX, buttonY, buttonWidth, buttonHeight), "RDL_Reminder_OK".Translate()))
            {
                Close();
            }

            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }
    }
}
