using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;

namespace GSTHD
{
    /// <summary>
    /// The layout's "Groups": a group has a Name, X, Y, an optional Visible, and lists of elements by category
    /// ("Medallions", "Items"...) placed relative to it, or other groups. They become ordinary elements at absolute
    /// positions before anything else reads the layout (Default sections, scale). Grouped and ungrouped elements are
    /// all kept; a category takes its place in the layout where it first appears, its elements in the file's order.
    /// </summary>
    static class LayoutGroups
    {
        public const string Key = "Groups";
        // In messages: "Rewards › GreenMedallion"
        public const string PathSeparator = " › ";

        /// <param name="paths">Filled with the group path of each grouped element.</param>
        public static JObject Resolve(JObject json, string filePath, ConditionalWeakTable<JToken, string> paths)
        {
            if (json[Key] == null) return json;

            var resolved = new JObject();
            foreach (var property in json)
            {
                if (property.Key == Key)
                    AddGroups(resolved, property.Value, 0, 0, null, filePath, paths);
                else
                    Add(resolved, property.Key, property.Value);
            }
            return resolved;
        }

        private static void Add(JObject resolved, string category, JToken value)
        {
            if (resolved[category] is JArray existing && value is JArray elements)
            {
                foreach (var element in elements)
                    existing.Add(element.DeepClone());
            }
            else
            {
                resolved[category] = value.DeepClone();
            }
        }

        private static void AddGroups(JObject resolved, JToken groups, int x, int y, string parentPath,
            string filePath, ConditionalWeakTable<JToken, string> paths)
        {
            if (!(groups is JArray list))
                throw new InvalidLayoutFileException(filePath, $"{Named(parentPath, Key)}: invalid format");

            foreach (var item in list)
            {
                if (!(item is JObject group))
                    throw new InvalidLayoutFileException(filePath, $"{Named(parentPath, Key)}: invalid format");

                string path = Named(parentPath, group["Name"]?.Type == JTokenType.String ? (string)group["Name"] : Key);
                if (!IsVisible(group, path, filePath)) continue;
                int groupX = x + Number(group, "X", path, filePath);
                int groupY = y + Number(group, "Y", path, filePath);

                foreach (var property in group)
                {
                    if (property.Key == Key)
                    {
                        AddGroups(resolved, property.Value, groupX, groupY, path, filePath, paths);
                        continue;
                    }
                    if (!(property.Value is JArray elements)) continue;

                    JToken existing = resolved[property.Key];
                    // Not a list: "invalid format" for the category anyway
                    if (existing != null && !(existing is JArray)) continue;
                    var target = (JArray)existing;
                    if (target == null)
                    {
                        target = new JArray();
                        resolved[property.Key] = target;
                    }
                    foreach (var element in elements)
                    {
                        // Without a parent: Json.NET would add a copy, unknown to paths
                        var copy = element.DeepClone();
                        if (copy is JObject obj)
                        {
                            Shift(obj, "X", groupX);
                            Shift(obj, "Y", groupY);
                            paths.Add(obj, path);
                        }
                        target.Add(copy);
                    }
                }
            }
        }

        private static string Named(string parentPath, string name) =>
            parentPath == null ? name : parentPath + PathSeparator + name;

        /// <summary>Added to the element's own position; a value that is not a number is left for the usual message.</summary>
        private static void Shift(JObject element, string key, int offset)
        {
            JToken value = element[key];
            if (value == null)
                element[key] = offset;
            else if (TryNumber(value, out int number))
                element[key] = number + offset;
        }

        private static int Number(JObject group, string key, string path, string filePath)
        {
            JToken value = group[key];
            if (value == null) return 0;
            if (TryNumber(value, out int number)) return number;
            throw new InvalidLayoutFileException(filePath, $"{path}: invalid {key} ({value.ToString(Newtonsoft.Json.Formatting.None)})");
        }

        private static bool TryNumber(JToken value, out int number)
        {
            number = 0;
            switch (value.Type)
            {
                case JTokenType.Integer:
                    number = (int)value;
                    return true;
                case JTokenType.Float:
                    number = (int)System.Math.Round((double)value);
                    return true;
                case JTokenType.String:
                    return int.TryParse(((string)value).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
                default:
                    return false;
            }
        }

        private static bool IsVisible(JObject group, string path, string filePath)
        {
            JToken value = group["Visible"];
            if (value == null) return true;
            if (value.Type == JTokenType.Boolean) return (bool)value;
            if (value.Type == JTokenType.String && bool.TryParse(((string)value).Trim(), out bool visible)) return visible;
            throw new InvalidLayoutFileException(filePath, $"{path}: invalid Visible ({value.ToString(Newtonsoft.Json.Formatting.None)})");
        }
    }
}
