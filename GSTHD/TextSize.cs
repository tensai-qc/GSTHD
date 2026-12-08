using System;
using System.Globalization;
using Newtonsoft.Json;

namespace GSTHD
{
    /// <summary>
    /// A font size in a layout or settings.json: 13 or "13" (points, as always), "13.5pt" or "18px" (pixels at 100 %).
    /// </summary>
    [JsonConverter(typeof(TextSizeConverter))]
    public struct TextSize
    {
        public readonly float Value;
        public readonly bool InPixels;
        private readonly double factor;   // the layout's Scale; 0: not scaled

        private TextSize(float value, bool inPixels, double factor)
        {
            Value = value;
            InPixels = inPixels;
            this.factor = factor;
        }

        public static TextSize Points(float value) => new TextSize(value, false, 1);
        public static TextSize Pixels(float value) => new TextSize(value, true, 1);

        public bool IsSet => Value > 0;

        public TextSize Scaled(double scale) => new TextSize(Value, InPixels, Factor * scale);

        /// <summary>The layout's Scale applied by Scaled.</summary>
        public double Factor => factor == 0 ? 1 : factor;

        public TextSize Unscaled => new TextSize(Value, InPixels, 1);

        /// <summary>
        /// In pixels at 96 DPI, scaled, not rounded. Points are first rounded to whole pixels: the size layouts were
        /// designed with (8 pt: 11 px).
        /// </summary>
        public double PixelsAt96 => (InPixels ? Value : System.Math.Round(Value * 96 / 72)) * Factor;

        public override string ToString()
        {
            string value = Value.ToString(CultureInfo.InvariantCulture);
            return InPixels ? value + "px" : value + "pt";
        }

        public static bool TryParse(string text, out TextSize size)
        {
            size = default(TextSize);
            text = text.Trim();
            bool inPixels = text.EndsWith("px", StringComparison.OrdinalIgnoreCase);
            if (inPixels || text.EndsWith("pt", StringComparison.OrdinalIgnoreCase))
                text = text.Substring(0, text.Length - 2).TrimEnd();
            if (!float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float value))
                return false;
            size = new TextSize(value, inPixels, 1);
            return true;
        }
    }

    class TextSizeConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(TextSize) || objectType == typeof(TextSize?);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            switch (reader.TokenType)
            {
                case JsonToken.Null when objectType == typeof(TextSize?):
                    return null;
                case JsonToken.Integer:
                case JsonToken.Float:
                    double number = Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture);
                    if (number >= 0) return TextSize.Points((float)number);
                    break;
                case JsonToken.String:
                    if (TextSize.TryParse((string)reader.Value, out TextSize size)) return size;
                    break;
            }
            // With the path: the message names the value ("Sticks: invalid FontSize ("17pz")")
            var info = reader as IJsonLineInfo;
            throw new JsonSerializationException($"Invalid font size: {reader.Value}", reader.Path,
                info?.LineNumber ?? 0, info?.LinePosition ?? 0, null);
        }

        // settings.json: as read (a whole number of points stays a number)
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            var size = (TextSize)value;
            if (!size.InPixels && size.Value == System.Math.Floor(size.Value))
                writer.WriteValue((int)size.Value);
            else
                writer.WriteValue(size.ToString());
        }
    }
}
