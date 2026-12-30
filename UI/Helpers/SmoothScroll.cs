namespace OMR_Form
{
    /// <summary>
    /// Scrolling fixes shared by every scrolling container in the app.
    ///
    /// The problem: in a normal WinForms scroll panel, dragging the scrollbar thumb sends a stream of scroll
    /// messages, and Windows only repaints between messages when the mouse pauses. With many custom-painted
    /// children (our student cards) the content then lags behind the thumb or jumps, while the mouse wheel,
    /// which sends one message per notch, looks fine. Wheel steps were also tiny compared to thumb movement.
    ///
    /// The fix: (1) double-buffer the panel, (2) repaint immediately after every scroll message, so the
    /// content follows the thumb live, and (3) give arrow clicks / wheel notches a sensible pixel step.
    /// </summary>
    internal static class ScrollFix
    {
        private const int WM_HSCROLL = 0x0114;
        private const int WM_VSCROLL = 0x0115;

        public static bool IsScrollMessage(int msg) => msg == WM_VSCROLL || msg == WM_HSCROLL;

        /// Pixel step for one arrow click or wheel notch (x lines per notch, set by Windows).
        public static void TuneSteps(ScrollableControl c)
        {
            int step = (int)Math.Round(36 * c.DeviceDpi / 96.0);
            c.VerticalScroll.SmallChange = step;
            c.HorizontalScroll.SmallChange = step;
        }
    }

    internal class SmoothPanel : Panel
    {
        public SmoothPanel()
        {
            DoubleBuffered = true;
            AutoScroll = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ScrollFix.TuneSteps(this);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (ScrollFix.IsScrollMessage(m.Msg)) Update();   // paint now, don't wait for the mouse to stop
        }
    }

    internal class SmoothFlowPanel : FlowLayoutPanel
    {
        public SmoothFlowPanel()
        {
            DoubleBuffered = true;
            AutoScroll = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ScrollFix.TuneSteps(this);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (ScrollFix.IsScrollMessage(m.Msg)) Update();
        }
    }

    internal class SmoothUserControl : UserControl
    {
        public SmoothUserControl()
        {
            DoubleBuffered = true;
            AutoScroll = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ScrollFix.TuneSteps(this);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (ScrollFix.IsScrollMessage(m.Msg)) Update();
        }
    }
}
