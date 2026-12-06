using Newtonsoft.Json;
using System;
using System.IO;

namespace GSTHD.Util
{
    public static class JsonIO
    {
        public static T Read<T>(string filePath)
            where T : new()
        {
            if (File.Exists(filePath))
                return JsonConvert.DeserializeObject<T>(File.ReadAllText(filePath));
            else
            {
                var obj = new T();
                Write(obj, filePath);
                return obj;
            }
        }

        public static void Write<T>(T obj, string filePath)
        {
            var str = JsonConvert.SerializeObject(obj, Formatting.Indented);
            File.WriteAllText(filePath, str);
        }
    }
}
