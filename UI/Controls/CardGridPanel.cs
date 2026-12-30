using System.ComponentModel;

namespace OMR_Form
{
    /// <summary>
    /// Holds the student cards in a neat grid with exactly N cards per row (4, 6 or 8).
    /// Cards are positioned by hand (not by a FlowLayoutPanel), so resizing the window or changing the
    /// column count just moves the existing cards: nothing is rebuilt, and scrolling stays smooth.
    /// </summary>
    internal sealed class CardGridPanel : SmoothPanel
    {
        private readonly List<StudentCard> cards = new();
        private int columns = 6;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Columns
        {
            get => columns;
            set
            {
                if (columns == value) return;
                columns = Math.Max(1, value);
                LayoutCards();
            }
        }

        public IReadOnlyList<StudentCard> Cards => cards;

        public CardGridPanel()
        {
            BackColor = Color.White;
            Resize += (s, e) => LayoutCards();
        }

        /// Replace all cards (dispose the old ones so no handles leak).
        public void SetCards(IEnumerable<StudentCard> newCards)
        {
            SuspendLayout();
            foreach (var old in cards)
            {
                Controls.Remove(old);
                old.Dispose();
            }
            cards.Clear();
            foreach (var c in newCards)
            {
                cards.Add(c);
                Controls.Add(c);
            }
            ResumeLayout(false);
            LayoutCards();
        }

        public void LayoutCards()
        {
            if (cards.Count == 0)
            {
                AutoScrollMinSize = Size.Empty;
                return;
            }

            int pad = UiHelper.Px(this, 16);
            int gap = UiHelper.Px(this, 12);

            // Use the outer Width (it does not change when the scrollbar appears) so the layout never flip-flops.
            int available = Width - 2 * pad - SystemInformation.VerticalScrollBarWidth;
            int cardWidth = Math.Max(UiHelper.Px(this, 90), (available - gap * (columns - 1)) / columns);
            int cardHeight = StudentCard.HeightFor(cardWidth, DeviceDpi / 96f);

            // Children are positioned relative to the scrolled area, so add the current scroll offset.
            Point scroll = AutoScrollPosition;   // zero or negative

            SuspendLayout();
            for (int i = 0; i < cards.Count; i++)
            {
                int row = i / columns;
                int col = i % columns;
                int x = pad + col * (cardWidth + gap);
                int y = pad + row * (cardHeight + gap);

                cards[i].Size = new Size(cardWidth, cardHeight);
                cards[i].Location = new Point(x + scroll.X, y + scroll.Y);
            }
            int rows = (cards.Count + columns - 1) / columns;
            AutoScrollMinSize = new Size(0, pad * 2 + rows * cardHeight + (rows - 1) * gap);
            ResumeLayout(false);
        }

        public void ScrollTo(StudentCard card) => ScrollControlIntoView(card);
    }
}
