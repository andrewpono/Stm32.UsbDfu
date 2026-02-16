using System;
using System.Collections.Generic;
using System.Globalization;


namespace Anp.Stm32.UsbDfu.Cli
{
    /// <summary>
    /// Minimal '--key value' argument parser.
    /// Supports: --key value, --key=value, --flag (becomes "true").
    /// Short options: -h (becomes key "h" with value "true").
    /// </summary>
    internal sealed class ArgMap
    {
        private readonly Dictionary<string, List<string>> _values;

        private ArgMap(Dictionary<string, List<string>> values)
        {
            _values = values;
        }

        public static ArgMap Parse(string[] args)
        {
            var dict = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            if (args == null)
                return new ArgMap(dict);

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i] ?? string.Empty;

                if (a == "--")
                    break;

                if (a.StartsWith("--", StringComparison.Ordinal))
                {
                    string key;
                    string value = null;

                    int eq = a.IndexOf('=');
                    if (eq >= 0)
                    {
                        key = a.Substring(2, eq - 2);
                        value = a.Substring(eq + 1);
                    }
                    else
                    {
                        key = a.Substring(2);
                        if ((i + 1) < args.Length && !IsOptionToken(args[i + 1]))
                        {
                            value = args[i + 1];
                            i++;
                        }
                    }

                    if (string.IsNullOrWhiteSpace(key))
                        continue;

                    if (value == null)
                        value = "true";

                    Add(dict, key, value);
                }
                else if (a.StartsWith("-", StringComparison.Ordinal) && a.Length > 1)
                {
                    string shortKey = a.Substring(1);
                    Add(dict, shortKey, "true");
                }
            }

            return new ArgMap(dict);
        }

        private static bool IsOptionToken(string token)
        {
            if (token == null || token == "-")
                return false;
            return token.StartsWith("-", StringComparison.Ordinal);
        }

        private static void Add(Dictionary<string, List<string>> dict, string key, string value)
        {
            List<string> list;
            if (!dict.TryGetValue(key, out list))
            {
                list = new List<string>();
                dict[key] = list;
            }
            list.Add(value ?? string.Empty);
        }

        public bool Has(string key) => key != null && _values.ContainsKey(key);

        public string GetString(string key, string defaultValue = null)
        {
            if (key != null && _values.TryGetValue(key, out List<string> list) && list.Count > 0)
                return list[0];
            return defaultValue;
        }

        public bool GetBool(string key, bool defaultValue)
        {
            string s = GetString(key, null);
            if (s == null)
                return defaultValue;

            if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "1", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "0", StringComparison.OrdinalIgnoreCase))
                return false;

            return defaultValue;
        }

        public int GetInt32(string key, int defaultValue = 0)
        {
            string s = GetString(key, null);
            return s == null ? defaultValue : ParseInt32Flexible(s, key);
        }

        public int? GetInt32Nullable(string key)
        {
            string s = GetString(key, null);
            return s == null ? (int?)null : ParseInt32Flexible(s, key);
        }

        public uint GetUInt32(string key)
        {
            string s = GetString(key, null);
            if (s == null)
                throw new ArgumentException("Missing required option: --" + key);
            return ParseUInt32Flexible(s, key);
        }

        public uint? GetUInt32Nullable(string key)
        {
            string s = GetString(key, null);
            return s == null ? (uint?)null : ParseUInt32Flexible(s, key);
        }

        public ushort? GetUShortNullable(string key)
        {
            string s = GetString(key, null);
            if (s == null)
                return null;

            uint v = ParseUInt32Flexible(s, key);
            if (v > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(key, "Value out of range for ushort: " + s);
            return (ushort)v;
        }

        private static int ParseInt32Flexible(string s, string keyName)
        {
            if (s == null)
                throw new ArgumentNullException(nameof(s));

            s = s.Trim();

            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v))
                    return v;
                throw new FormatException("Invalid hex int value for --" + keyName + ": " + s);
            }

            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result))
                return result;

            throw new FormatException("Invalid int value for --" + keyName + ": " + s);
        }

        private static uint ParseUInt32Flexible(string s, string keyName)
        {
            if (s == null)
                throw new ArgumentNullException(nameof(s));

            s = s.Trim();

            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                if (uint.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v))
                    return v;
                throw new FormatException("Invalid hex uint value for --" + keyName + ": " + s);
            }

            uint result;
            if (uint.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
                return result;

            throw new FormatException("Invalid uint value for --" + keyName + ": " + s +
                " (use 0x prefix for hexadecimal)");
        }
    }
}



//using System;
//using System.Collections.Generic;
//using System.Globalization;


//namespace Anp.Stm32.DfuUsb.Cli
//{
//    /// <summary>
//    /// Minimal '--key value' argument parser.
//    /// Supports: --key value, --key=value, --flag (becomes "true").
//    /// Short options: -h (becomes key "h" with value "true").
//    /// </summary>
//    internal sealed class ArgMap
//    {
//        private readonly Dictionary<string, List<string>> _values;

//        private ArgMap(Dictionary<string, List<string>> values)
//        {
//            _values = values;
//        }

//        public static ArgMap Parse(string[] args)
//        {
//            var dict = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

//            if (args == null)
//                return new ArgMap(dict);

//            for (int i = 0; i < args.Length; i++)
//            {
//                string a = args[i] ?? string.Empty;

//                if (a == "--")
//                    break;

//                if (a.StartsWith("--", StringComparison.Ordinal))
//                {
//                    string key;
//                    string value = null;

//                    int eq = a.IndexOf('=');
//                    if (eq >= 0)
//                    {
//                        key = a.Substring(2, eq - 2);
//                        value = a.Substring(eq + 1);
//                    }
//                    else
//                    {
//                        key = a.Substring(2);
//                        if ((i + 1) < args.Length && !IsOptionToken(args[i + 1]))
//                        {
//                            value = args[i + 1];
//                            i++;
//                        }
//                    }

//                    if (string.IsNullOrWhiteSpace(key))
//                        continue;

//                    if (value == null)
//                        value = "true";

//                    Add(dict, key, value);
//                }
//                else if (a.StartsWith("-", StringComparison.Ordinal) && a.Length > 1)
//                {
//                    string shortKey = a.Substring(1);
//                    Add(dict, shortKey, "true");
//                }
//            }

//            return new ArgMap(dict);
//        }

//        private static bool IsOptionToken(string token)
//        {
//            if (token == null || token == "-")
//                return false;
//            return token.StartsWith("-", StringComparison.Ordinal);
//        }

//        private static void Add(Dictionary<string, List<string>> dict, string key, string value)
//        {
//            List<string> list;
//            if (!dict.TryGetValue(key, out list))
//            {
//                list = new List<string>();
//                dict[key] = list;
//            }
//            list.Add(value ?? string.Empty);
//        }

//        public bool Has(string key) => key != null && _values.ContainsKey(key);

//        public string GetString(string key, string defaultValue = null)
//        {
//            List<string> list;
//            if (key != null && _values.TryGetValue(key, out list) && list.Count > 0)
//                return list[0];
//            return defaultValue;
//        }

//        public bool GetBool(string key, bool defaultValue)
//        {
//            string s = GetString(key, null);
//            if (s == null)
//                return defaultValue;

//            if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase) ||
//                string.Equals(s, "1", StringComparison.OrdinalIgnoreCase))
//                return true;
//            if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase) ||
//                string.Equals(s, "0", StringComparison.OrdinalIgnoreCase))
//                return false;

//            return defaultValue;
//        }

//        public int GetInt32(string key, int defaultValue = 0)
//        {
//            string s = GetString(key, null);
//            return s == null ? defaultValue : ParseInt32Flexible(s, key);
//        }

//        public int? GetInt32Nullable(string key)
//        {
//            string s = GetString(key, null);
//            return s == null ? (int?)null : ParseInt32Flexible(s, key);
//        }

//        public uint GetUInt32(string key)
//        {
//            string s = GetString(key, null);
//            if (s == null)
//                throw new ArgumentException("Missing required option: --" + key);
//            return ParseUInt32Flexible(s, key);
//        }

//        public uint? GetUInt32Nullable(string key)
//        {
//            string s = GetString(key, null);
//            return s == null ? (uint?)null : ParseUInt32Flexible(s, key);
//        }

//        public ushort? GetUShortNullable(string key)
//        {
//            string s = GetString(key, null);
//            if (s == null)
//                return null;

//            uint v = ParseUInt32Flexible(s, key);
//            if (v > ushort.MaxValue)
//                throw new ArgumentOutOfRangeException(key, "Value out of range for ushort: " + s);
//            return (ushort)v;
//        }

//        private static int ParseInt32Flexible(string s, string keyName)
//        {
//            if (s == null)
//                throw new ArgumentNullException(nameof(s));

//            s = s.Trim();

//            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
//            {
//                int v;
//                if (int.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
//                    return v;
//                throw new FormatException("Invalid hex int value for --" + keyName + ": " + s);
//            }

//            int result;
//            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
//                return result;

//            throw new FormatException("Invalid int value for --" + keyName + ": " + s);
//        }

//        private static uint ParseUInt32Flexible(string s, string keyName)
//        {
//            if (s == null)
//                throw new ArgumentNullException(nameof(s));

//            s = s.Trim();

//            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
//            {
//                if (uint.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v))
//                    return v;
//                throw new FormatException("Invalid hex uint value for --" + keyName + ": " + s);
//            }

//            uint result;
//            if (uint.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
//                return result;

//            throw new FormatException("Invalid uint value for --" + keyName + ": " + s +
//                " (use 0x prefix for hexadecimal)");
//        }
//    }
//}
