using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GSTHD
{
    /// <summary>
    /// The layout's "Groups": a group has a Name, X, Y, an optional Visible, and lists of elements by category
    /// ("Medallions", "Items"...) placed relative to it, or other groups. They become ordinary elements at absolute
    /// positions before anything else reads the layout (Default sections, scale). Grouped and ungrouped elements are
    /// all kept; a category takes its place in the layout where it first appears, its elements in the file's order.
    ///
    /// A group can take its contents from a template ("Template": "Templates/Tensai/items.json", a file written like a
    /// group, shared by layouts). The group's own elements and groups change those of the template with the same name
    /// (only the properties they write; arrays replaced) or are added. The template's AppSize comes under the layout's.
    /// </summary>
    static class LayoutGroups
    {
        public const string Key = "Groups";
        public const string TemplateKey = "Template";
        // In messages: "Rewards › GreenMedallion"
        public const string PathSeparator = " › ";

        private static readonly string[] SettingsKeys = { "LayoutSettings", "AppSize" };

        private static readonly JsonMergeSettings ReplaceArrays = new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace };

        private class Context
        {
            public string FilePath;
            public ConditionalWeakTable<JToken, string> Paths;
            public Func<string, string> ReadTemplate;
            // Templates being expanded: one that uses itself would never end
            public readonly List<string> Expanding = new List<string>();
            public JObject Settings;
        }

        /// <param name="paths">Filled with the group path of each grouped element.</param>
        /// <param name="readTemplate">A template's text, or null if there is no such file.</param>
        public static JObject Resolve(JObject json, string filePath, ConditionalWeakTable<JToken, string> paths,
            Func<string, string> readTemplate)
        {
            if (json[Key] == null) return json;

            var context = new Context { FilePath = filePath, Paths = paths, ReadTemplate = readTemplate };
            var resolved = new JObject();
            foreach (var property in json)
            {
                if (property.Key == Key)
                    AddGroups(resolved, property.Value, 0, 0, null, context);
                else
                    Add(resolved, property.Key, property.Value);
            }

            if (context.Settings != null)
            {
                string key = SettingsKeys.FirstOrDefault(k => resolved[k] is JObject) ?? "AppSize";
                var settings = context.Settings;
                if (resolved[key] is JObject own)
                    settings.Merge(own, ReplaceArrays);
                resolved[key] = settings;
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

        private static void AddGroups(JObject resolved, JToken groups, int x, int y, string parentPath, Context context)
        {
            if (!(groups is JArray list))
                throw Invalid(context, $"{Named(parentPath, Key)}: invalid format");

            foreach (var item in list)
            {
                if (!(item is JObject group))
                    throw Invalid(context, $"{Named(parentPath, Key)}: invalid format");

                string path = Named(parentPath, group["Name"]?.Type == JTokenType.String ? (string)group["Name"] : Key);
                if (!IsVisible(group, path, context)) continue;

                string template = TemplateOf(group, path, context);
                if (template != null)
                {
                    group = Override(LoadTemplate(template, path, context), group);
                    context.Expanding.Add(template);
                }
                AddGroup(resolved, group, x, y, path, context);
                if (template != null)
                    context.Expanding.RemoveAt(context.Expanding.Count - 1);
            }
        }

        private static void AddGroup(JObject resolved, JObject group, int x, int y, string path, Context context)
        {
            int groupX = x + Number(group, "X", path, context);
            int groupY = y + Number(group, "Y", path, context);

            foreach (var property in group)
            {
                if (property.Key == Key)
                {
                    AddGroups(resolved, property.Value, groupX, groupY, path, context);
                    continue;
                }
                if (SettingsKeys.Contains(property.Key) && property.Value is JObject settings)
                {
                    // A template's: the layout's own and those met first win
                    var merged = (JObject)settings.DeepClone();
                    if (context.Settings != null)
                        merged.Merge(context.Settings, ReplaceArrays);
                    context.Settings = merged;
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
                        context.Paths.Add(obj, path);
                    }
                    target.Add(copy);
                }
            }
        }

        private static string TemplateOf(JObject group, string path, Context context)
        {
            JToken value = group[TemplateKey];
            if (value == null) return null;
            if (value.Type == JTokenType.String && ((string)value).Trim().Length > 0) return ((string)value).Trim();
            throw Invalid(context, $"{path}: invalid Template ({value.ToString(Formatting.None)})");
        }

        /// <summary>The template's contents, with those of the template it is itself based on, if any.</summary>
        private static JObject LoadTemplate(string file, string path, Context context)
        {
            if (context.Expanding.Contains(file, StringComparer.OrdinalIgnoreCase))
                throw Invalid(context, $"{path}: the template {file} uses itself");

            string text;
            try
            {
                text = context.ReadTemplate(file);
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                text = null;
            }
            if (text == null)
                throw Invalid(context, $"{path}: template not found ({file})");

            JToken parsed;
            try
            {
                parsed = JToken.Parse(text);
            }
            catch (JsonReaderException ex)
            {
                throw Invalid(context, ex.LineNumber > 0
                    ? $"{path}: the template {file} is not valid JSON (line {ex.LineNumber})"
                    : $"{path}: the template {file} is not valid JSON");
            }
            if (!(parsed is JObject template))
                throw Invalid(context, $"{path}: the template {file} is not a group");

            string baseTemplate = TemplateOf(template, path, context);
            if (baseTemplate == null) return template;

            context.Expanding.Add(file);
            try
            {
                return Override(LoadTemplate(baseTemplate, path, context), template);
            }
            finally
            {
                context.Expanding.RemoveAt(context.Expanding.Count - 1);
            }
        }

        /// <summary>
        /// The template with the group's properties: in lists, an object named like one of the template changes it
        /// (a group: the same, recursively; an element: the properties written, arrays replaced), others are added.
        /// </summary>
        private static JObject Override(JObject template, JObject group)
        {
            var result = (JObject)template.DeepClone();
            result.Remove(TemplateKey);
            foreach (var property in group)
            {
                if (property.Key == TemplateKey) continue;

                JToken existing = result[property.Key];
                if (existing is JArray list && property.Value is JArray changes)
                {
                    foreach (var change in changes)
                    {
                        string name = (change as JObject)?["Name"]?.Type == JTokenType.String ? (string)change["Name"] : null;
                        var matches = name == null ? new List<JObject>() :
                            list.OfType<JObject>().Where(e => e["Name"]?.Type == JTokenType.String && (string)e["Name"] == name).ToList();
                        if (matches.Count == 0)
                        {
                            list.Add(change.DeepClone());
                            continue;
                        }
                        foreach (var match in matches)
                        {
                            if (property.Key == Key)
                                match.Replace(Override(match, (JObject)change));
                            else
                                match.Merge(change, ReplaceArrays);
                        }
                    }
                }
                else if (existing is JObject settings && property.Value is JObject ownSettings)
                {
                    settings.Merge(ownSettings, ReplaceArrays);
                }
                else
                {
                    result[property.Key] = property.Value.DeepClone();
                }
            }
            return result;
        }

        private static InvalidLayoutFileException Invalid(Context context, string message) =>
            new InvalidLayoutFileException(context.FilePath, message);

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

        private static int Number(JObject group, string key, string path, Context context)
        {
            JToken value = group[key];
            if (value == null) return 0;
            if (TryNumber(value, out int number)) return number;
            throw Invalid(context, $"{path}: invalid {key} ({value.ToString(Formatting.None)})");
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

        private static bool IsVisible(JObject group, string path, Context context)
        {
            JToken value = group["Visible"];
            if (value == null) return true;
            if (value.Type == JTokenType.Boolean) return (bool)value;
            if (value.Type == JTokenType.String && bool.TryParse(((string)value).Trim(), out bool visible)) return visible;
            throw Invalid(context, $"{path}: invalid Visible ({value.ToString(Formatting.None)})");
        }
    }
}
