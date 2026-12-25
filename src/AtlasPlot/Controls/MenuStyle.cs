using Color = ScottPlot.Color;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// The look of a drawn menu (<see cref="ContextMenu"/>, the context menu, <see cref="DropDownButton"/>,
    /// <see cref="Menu"/>): a rounded panel with a soft shadow, rounded highlights under the mouse. Start from a
    /// preset (<see cref="Light"/>, <see cref="Dark"/>, <see cref="Accent"/>) and change what you like.
    /// </summary>
    public class MenuStyle
    {
        /// <summary>Corner radius of the panel, in pixels.</summary>
        public float CornerRadius { get; set; } = 6;
        /// <summary>Corner radius of the highlight under the mouse.</summary>
        public float ItemCornerRadius { get; set; } = 4;
        /// <summary>Height of an item.</summary>
        public float ItemHeight { get; set; } = 30;
        /// <summary>Height taken by a separator.</summary>
        public float SeparatorHeight { get; set; } = 9;
        /// <summary>Space between an item's edge and its text.</summary>
        public float PaddingX { get; set; } = 12;
        /// <summary>Space between the panel's edge and its items.</summary>
        public float Inset { get; set; } = 4;
        /// <summary>The narrowest panel.</summary>
        public float MinWidth { get; set; } = 180;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 13;
        /// <summary>Background of the panel.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Border of the panel.</summary>
        public Color BorderColor { get; set; } = new Color(224, 224, 224);
        /// <summary>Border width (0: none).</summary>
        public float BorderWidth { get; set; } = 1;
        /// <summary>Text of an item.</summary>
        public Color TextColor { get; set; } = new Color(36, 36, 36);
        /// <summary>Text of a disabled item.</summary>
        public Color DisabledTextColor { get; set; } = new Color(189, 189, 189);
        /// <summary>Text of the shortcuts and the submenu arrow.</summary>
        public Color ShortcutColor { get; set; } = new Color(97, 97, 97);
        /// <summary>Highlight of the item under the mouse.</summary>
        public Color HoverFillColor { get; set; } = new Color(245, 245, 245);
        /// <summary>Text of the item under the mouse.</summary>
        public Color HoverTextColor { get; set; } = new Color(36, 36, 36);
        /// <summary>Separator lines.</summary>
        public Color SeparatorColor { get; set; } = new Color(224, 224, 224);
        /// <summary>Check marks.</summary>
        public Color CheckColor { get; set; } = new Color(15, 108, 189);
        /// <summary>Shadow under the panel (transparent: none).</summary>
        public Color ShadowColor { get; set; } = new Color(0, 0, 0, 40);
        /// <summary>Blur of the shadow, in pixels.</summary>
        public float ShadowBlur { get; set; } = 16;
        /// <summary>How far down the shadow falls.</summary>
        public float ShadowOffsetY { get; set; } = 5;

        /// <summary>
        /// Frosted glass: blur of what lies below the menu, in pixels (0: none). Use it with a translucent
        /// <see cref="FillColor"/>. The plot below is drawn again for it (not in SVG and PDF).
        /// </summary>
        public float BackdropBlur { get; set; }

        /// <summary>A copy to change without touching this one.</summary>
        public MenuStyle Clone() { return (MenuStyle)MemberwiseClone(); }

        /// <summary>White panel, gray highlight, blue check marks.</summary>
        public static MenuStyle Light() { return new MenuStyle(); }

        /// <summary>Dark gray panel with light text.</summary>
        public static MenuStyle Dark()
        {
            return new MenuStyle
            {
                FillColor = new Color(41, 41, 41), BorderColor = new Color(61, 61, 61), TextColor = new Color(245, 245, 245),
                DisabledTextColor = new Color(92, 92, 92), ShortcutColor = new Color(173, 173, 173),
                HoverFillColor = new Color(61, 61, 61), HoverTextColor = new Color(255, 255, 255),
                SeparatorColor = new Color(61, 61, 61), CheckColor = new Color(71, 158, 245), ShadowColor = new Color(0, 0, 0, 90),
            };
        }

        /// <summary>Frosted glass: a translucent white panel over a blurred plot.</summary>
        public static MenuStyle Frosted()
        {
            return new MenuStyle
            {
                FillColor = new Color(255, 255, 255, 150), BorderColor = new Color(255, 255, 255, 200), BackdropBlur = 14,
                HoverFillColor = new Color(0, 0, 0, 22), SeparatorColor = new Color(0, 0, 0, 30), ShadowColor = new Color(0, 0, 0, 40),
            };
        }

        /// <summary>Dark frosted glass: a translucent dark panel over a blurred plot.</summary>
        public static MenuStyle FrostedDark()
        {
            MenuStyle s = Dark();
            s.FillColor = new Color(31, 31, 31, 160);
            s.BorderColor = new Color(255, 255, 255, 40);
            s.HoverFillColor = new Color(255, 255, 255, 36);
            s.SeparatorColor = new Color(255, 255, 255, 40);
            s.BackdropBlur = 14;
            return s;
        }

        /// <summary>White panel whose highlight is filled with <paramref name="color"/> (default blue) and white text.</summary>
        public static MenuStyle Accent(Color? color = null)
        {
            Color c = color ?? new Color(15, 108, 189);
            return new MenuStyle { HoverFillColor = c, HoverTextColor = new Color(255, 255, 255), CheckColor = c };
        }
    }
}
