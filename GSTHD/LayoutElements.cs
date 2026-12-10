using System;
using System.Collections.Generic;
using System.Drawing;
using Newtonsoft.Json;

namespace GSTHD
{
    public class LayoutScale
    {
        private readonly double userScale;
        private readonly double factor;

        public LayoutScale(double userScale, double displayScale)
        {
            this.userScale = userScale;
            factor = userScale * displayScale;
        }

        public int Pos(int v) => (int)Math.Round(v * factor);
        public int Floor(double v) => (int)Math.Floor(v * factor);
        public Size Pos(Size s) => new Size(Pos(s.Width), Pos(s.Height));
        public int Dim(int v) => v <= 0 ? v : Math.Max(1, Pos(v));
        public Size Dim(Size s) => new Size(Dim(s.Width), Dim(s.Height));

        // The display DPI is applied when the font is created (Dpi.CreateFont)
        public TextSize Font(TextSize v) => v.Scaled(userScale);
    }

    public abstract class LayoutElement
    {
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool Visible { get; set; }

        public virtual void Scale(LayoutScale s)
        {
            X = s.Pos(X);
            Y = s.Pos(Y);
        }
    }

    public class GenericLabel : LayoutElement
    {
        public string Text { get; set; }
        public TextSize FontSize { get; set; }
        public string FontName { get; set; }
        public FontStyle FontStyle { get; set; }
        public Color FontColor { get; set; }

        public override void Scale(LayoutScale s)
        {
            base.Scale(s);
            FontSize = s.Font(FontSize);
        }
    }

    public class GenericTextBox : LayoutElement
    {
        public Color BackColor { get; set; }
        public TextSize FontSize { get; set; }
        public string FontName { get; set; }
        public FontStyle FontStyle { get; set; }
        public Color FontColor { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public Color BorderColor { get; set; }
        public int TextPadding { get; set; }
        public int BorderRadius { get; set; }

        public override void Scale(LayoutScale s)
        {
            base.Scale(s);
            Width = s.Dim(Width);
            Height = s.Dim(Height);
            FontSize = s.Font(FontSize);
            TextPadding = s.Dim(TextPadding);
            BorderRadius = s.Dim(BorderRadius);
        }
    }

    public class ObjectPoint : LayoutElement
    {
        public string Id { get; set; }
        public Size Size { get; set; }
        public string[] ImageCollection { get; set; }
        public string[] TinyImageCollection { get; set; }

        public override void Scale(LayoutScale s)
        {
            base.Scale(s);
            Size = s.Dim(Size);
        }
    }

    public class ObjectPointItem : ObjectPoint
    {
        public Size CountPosition { get; set; }
        /// <summary>Right: a new digit is added on the left, the last one stays in place.</summary>
        public System.Windows.Forms.HorizontalAlignment CountAlignment { get; set; } = System.Windows.Forms.HorizontalAlignment.Center;
        public int? CountMin { get; set; }
        public int? CountMax { get; set; }
        public int? DefaultValue { get; set; }
        public int? Step { get; set; }
        public int[] Steps { get; set; }
        public bool HideMin { get; set; }
        public string FontName { get; set; }
        public TextSize FontSize { get; set; }
        public FontStyle FontStyle { get; set; }
        public Color FontColor { get; set; }
        public Color CountMaxFontColor { get; set; }

        [JsonIgnore] public bool IsCounter { get; set; }

        /// <summary>The counter label's top-left corner in the item, scaled.</summary>
        [JsonIgnore] public Point CountLocation { get; private set; }

        [JsonIgnore]
        public bool DeclaresCounter =>
            CountMin.HasValue || CountMax.HasValue || DefaultValue.HasValue || Step.HasValue || Steps != null;

        public override void Scale(LayoutScale s)
        {
            // Rounded once, down: rounding each term (half the item, the position, the label's half size) could
            // put the text a pixel lower or further right, cut when the layout places it flush with the edge.
            Size position = CountPosition.IsEmpty ? new Size(0, -7) : CountPosition;
            CountLocation = new Point(
                s.Floor(Size.Width / 2.0 + position.Width - 19),
                s.Floor(Size.Height / 2.0 + position.Height - 15));

            base.Scale(s);
            CountPosition = s.Pos(CountPosition);
            FontSize = s.Font(FontSize);
        }
    }

    public class ObjectPointSong : ObjectPoint
    {
        public string DragAndDropImageName { get; set; }
    }

    public class ObjectPointMedallion : ObjectPoint
    {
        public MedallionLabel Label { get; set; }

        public override void Scale(LayoutScale s)
        {
            base.Scale(s);
            if (Label?.FontSize != null) Label.FontSize = s.Font(Label.FontSize.Value);
        }
    }

    public class MedallionLabel
    {
        public string[] TextCollection { get; set; }
        public int? DefaultValue { get; set; }
        public bool? Wraparound { get; set; }
        public TextSize? FontSize { get; set; }
        public string FontName { get; set; }
        public FontStyle? FontStyle { get; set; }

        public static MedallionLabel WithDefaults(MedallionLabel label, MedallionLabel defaults)
        {
            label = label ?? new MedallionLabel();
            defaults = defaults ?? new MedallionLabel();
            return new MedallionLabel
            {
                TextCollection = label.TextCollection ?? defaults.TextCollection,
                DefaultValue = label.DefaultValue ?? defaults.DefaultValue,
                FontSize = label.FontSize ?? defaults.FontSize,
                FontName = label.FontName ?? defaults.FontName,
                FontStyle = label.FontStyle ?? defaults.FontStyle,
            };
        }
    }

    public class ObjectPointGrid : ObjectPoint
    {
        public int Columns { get; set; }
        public int Rows { get; set; }
        public Size Spacing { get; set; }

        public override void Scale(LayoutScale s)
        {
            base.Scale(s);
            Spacing = s.Pos(Spacing);
        }

        public IEnumerable<ObjectPoint> Cells()
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    yield return new ObjectPoint
                    {
                        Id = Id,
                        Name = Name,
                        X = X + column * (Size.Width + Spacing.Width),
                        Y = Y + row * (Size.Height + Spacing.Height),
                        Size = Size,
                        ImageCollection = ImageCollection,
                        TinyImageCollection = TinyImageCollection,
                        Visible = Visible,
                    };
                }
            }
        }
    }

    public class ObjectPointGoMode : ObjectPoint
    {
        public string BackgroundImage { get; set; }
        public float BackgroundImageIntensity { get; set; }
    }

    public abstract class ObjectPanel : LayoutElement
    {
        public Color BackColor { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int NbMaxRows { get; set; }
        public bool IsScrollable { get; set; }

        public string TextBoxName { get; set; }
        public Color TextBoxBackColor { get; set; }
        public string TextBoxFontName { get; set; }
        public TextSize TextBoxFontSize { get; set; }
        public FontStyle TextBoxFontStyle { get; set; }
        public int TextBoxHeight { get; set; }
        public string TextBoxText { get; set; }

        public Color LabelColor { get; set; }
        public Color LabelBackColor { get; set; }
        public string LabelFontName { get; set; }
        public TextSize LabelFontSize { get; set; }
        public FontStyle LabelFontStyle { get; set; }
        public int LabelHeight { get; set; }

        public override void Scale(LayoutScale s)
        {
            base.Scale(s);
            Width = s.Dim(Width);
            Height = s.Dim(Height);
            TextBoxHeight = s.Dim(TextBoxHeight);
            TextBoxFontSize = s.Font(TextBoxFontSize);
            LabelHeight = s.Dim(LabelHeight);
            LabelFontSize = s.Font(LabelFontSize);
        }
    }

    public class ObjectPanelWotH : ObjectPanel
    {
        public Size GossipStoneSize { get; set; }
        public int? GossipStoneCount { get; set; }
        public string[] GossipStoneImageCollection { get; set; }
        public int GossipStoneSpacing { get; set; }

        public int? PathGoalCount { get; set; }
        public string[] PathGoalImageCollection { get; set; }
        public int PathGoalSpacing { get; set; }
        public string[] WothColors { get; set; }
        public Color GoalBackColor { get; set; }

        public override void Scale(LayoutScale s)
        {
            base.Scale(s);
            GossipStoneSize = s.Dim(GossipStoneSize);
            GossipStoneSpacing = s.Pos(GossipStoneSpacing);
            PathGoalSpacing = s.Pos(PathGoalSpacing);
        }
    }

    public class ObjectPanelBarren : ObjectPanel
    {
        public int TextBoxWidth { get; set; }
        public int LabelWidth { get; set; }

        public override void Scale(LayoutScale s)
        {
            base.Scale(s);
            TextBoxWidth = s.Dim(TextBoxWidth);
            LabelWidth = s.Dim(LabelWidth);
        }
    }
}
