using Color = ScottPlot.Color;

namespace AtlasPlot.Controls
{
    /// <summary>The look of a <see cref="Ribbon"/>: colors, font and sizes.</summary>
    public class RibbonStyle
    {
        /// <summary>Background of the row of tabs.</summary>
        public Color TabRowColor { get; set; } = new Color(245, 245, 245);

        /// <summary>Background of the selected tab's content (and of the selected tab).</summary>
        public Color BodyColor { get; set; } = new Color(255, 255, 255);

        /// <summary>Lines around the body and the selected tab.</summary>
        public Color BorderColor { get; set; } = new Color(209, 209, 209);

        /// <summary>Text of the tabs that are not selected.</summary>
        public Color TabTextColor { get; set; } = new Color(66, 66, 66);

        /// <summary>Text of the selected tab.</summary>
        public Color SelectedTabTextColor { get; set; } = new Color(15, 108, 189);

        /// <summary>Text of buttons and labels, and the color of SVG icons that use <c>currentColor</c>.</summary>
        public Color TextColor { get; set; } = new Color(36, 36, 36);

        /// <summary>Text and icons of disabled items.</summary>
        public Color DisabledTextColor { get; set; } = new Color(189, 189, 189);

        /// <summary>Titles of the groups.</summary>
        public Color GroupHeaderColor { get; set; } = new Color(97, 97, 97);

        /// <summary>Lines between groups and separators.</summary>
        public Color SeparatorColor { get; set; } = new Color(224, 224, 224);

        /// <summary>Background of an item under the mouse.</summary>
        public Color HoverColor { get; set; } = new Color(0, 0, 0, 14);

        /// <summary>Background of an item pressed.</summary>
        public Color PressedColor { get; set; } = new Color(0, 0, 0, 34);

        /// <summary>Background of a toggle that is on, and of the selected gallery item.</summary>
        public Color CheckedColor { get; set; } = new Color(0, 0, 0, 24);

        /// <summary>The application (File) button and the outline of checked items.</summary>
        public Color AccentColor { get; set; } = new Color(15, 108, 189);

        /// <summary>Text of the application button.</summary>
        public Color AccentTextColor { get; set; } = new Color(255, 255, 255);

        /// <summary>Background of the key tips (Alt).</summary>
        public Color KeyTipColor { get; set; } = new Color(66, 66, 66, 235);

        /// <summary>Text of the key tips.</summary>
        public Color KeyTipTextColor { get; set; } = new Color(255, 255, 255);

        /// <summary>Shadow of the popups (a collapsed group, a gallery, a minimized ribbon).</summary>
        public Color ShadowColor { get; set; } = new Color(0, 0, 0, 60);

        /// <summary>Font family, or null for the default.</summary>
        public string FontName { get; set; }

        /// <summary>Font size of the items, in pixels.</summary>
        public float FontSize { get; set; } = 12;

        /// <summary>Height of the row of tabs.</summary>
        public float TabHeight { get; set; } = 32;

        /// <summary>Height of a row of medium and small items (three rows fit in a group).</summary>
        public float RowHeight { get; set; } = 24;

        /// <summary>Size of the icons of large buttons.</summary>
        public float LargeIconSize { get; set; } = 32;

        /// <summary>Size of the icons of medium and small buttons.</summary>
        public float SmallIconSize { get; set; } = 16;

        /// <summary>Corner radius of the item highlights.</summary>
        public float CornerRadius { get; set; } = 4;

        /// <summary>
        /// True (the default): the tabs are texts on the row, the chosen one with a line under it, and the groups lie on a card
        /// with round corners, as in today's Office. False: the chosen tab is a box joined to the groups, as in Office 2013.
        /// </summary>
        public bool UnderlinesTab { get; set; } = true;

        /// <summary>A copy, to change without touching this one.</summary>
        public RibbonStyle Clone() { return (RibbonStyle)MemberwiseClone(); }

        /// <summary>Light gray tabs over a white body.</summary>
        public static RibbonStyle Light() { return new RibbonStyle(); }

        /// <summary>Dark gray, for dark themes.</summary>
        public static RibbonStyle Dark()
        {
            return new RibbonStyle
            {
                TabRowColor = new Color(31, 31, 31),
                BodyColor = new Color(41, 41, 41),
                BorderColor = new Color(61, 61, 61),
                TabTextColor = new Color(173, 173, 173),
                SelectedTabTextColor = new Color(98, 171, 245),
                TextColor = new Color(245, 245, 245),
                DisabledTextColor = new Color(92, 92, 92),
                GroupHeaderColor = new Color(173, 173, 173),
                SeparatorColor = new Color(61, 61, 61),
                HoverColor = new Color(255, 255, 255, 24),
                PressedColor = new Color(255, 255, 255, 50),
                CheckedColor = new Color(255, 255, 255, 38),
                AccentColor = new Color(71, 158, 245),
                KeyTipColor = new Color(245, 245, 245, 235),
                KeyTipTextColor = new Color(31, 31, 31),
                ShadowColor = new Color(0, 0, 0, 120),
            };
        }

        /// <summary>A colored row of tabs over a light body, as the colorful theme of Office 2013 to 2019.</summary>
        public static RibbonStyle Office(Color? color = null)
        {
            Color c = color ?? new Color(43, 87, 154);
            return new RibbonStyle
            {
                TabRowColor = c,
                TabTextColor = new Color(255, 255, 255, 220),
                SelectedTabTextColor = c,
                BodyColor = new Color(248, 249, 250),
                AccentColor = c,
                BorderColor = new Color(214, 214, 214),
                HoverColor = new Color(229, 238, 252),
                PressedColor = new Color(191, 213, 248),
                CheckedColor = new Color(210, 226, 251),
                UnderlinesTab = false,
            };
        }

        /// <summary>Taller rows and larger text, for fingers (a phone or a tablet).</summary>
        public static RibbonStyle Touch()
        {
            return new RibbonStyle { FontSize = 14, TabHeight = 38, RowHeight = 30, LargeIconSize = 36, SmallIconSize = 20 };
        }
    }
}
