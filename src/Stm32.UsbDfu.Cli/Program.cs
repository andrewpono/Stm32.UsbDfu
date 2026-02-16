using Anp.Stm32.UsbDfu.Configuration;
using Anp.Stm32.UsbDfu.Dfu.Memory;
using Anp.Stm32.UsbDfu.Exceptions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;


namespace Anp.Stm32.UsbDfu.Cli
{
    internal static class Program
    {
        #region Constants

        private const string appName = "dfu";

        private static class Commands
        {
            public const string List = "list";
            public const string Info = "info";
            public const string Read = "read";
            public const string Write = "write";
            public const string Erase = "erase";
            public const string EraseAll = "erase-all";
            public const string Update = "update";
            public const string Reset = "reset";
            public const string Regions = "regions";
            public const string Layout = "layout";
            public const string Unlock = "unlock";
            public const string RemoveReadProtection = "remove-read-protection"; // alias for unlock

            public const string Watch = "watch";
            public const string Help = "help";
        }

        private static class ExitCodes
        {
            public const int Success = 0;
            public const int ShowedHelp = 0;
            public const int NoArgs = 1;
            public const int InvalidArgument = 2;
            public const int UnhandledException = 99;
        }

        #endregion

        private enum OutputFormat
        {
            Text = 0,
            Json = 1,
        }

        private static readonly HashSet<string> knownCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Commands.List,
            Commands.Info,
            Commands.Read,
            Commands.Write,
            Commands.Erase,
            Commands.EraseAll,
            Commands.Update,
            Commands.Reset,
            Commands.Regions,
            Commands.Layout,
            Commands.Unlock,
            Commands.RemoveReadProtection,
            Commands.Watch,
            Commands.Help,
        };

        // Options that consume a following value when specified as "--key value".
        // Used only to locate the command token when global options appear before the command.
        private static readonly HashSet<string> optionsWithValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "vid",
            "pid",
            "index",
            "path",
            "addr",
            "start",
            "end",
            "len",
            "in",
            "out",
            "region",
            "backends",
            "backend",
            "interval-ms",
            "mass-erase-timeout-ms",
            "mass-erase-timeout-s",
            "serial",
            "name-contains",
        };
        internal static readonly char[] separator = new[] { ',', '|', '+', ';' };

        private static bool IsHelpToken(string token) =>
            string.Equals(token, "-h", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(token, "--help", StringComparison.OrdinalIgnoreCase);

        private static bool IsVersionToken(string token) =>
            string.Equals(token, "-v", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(token, "--version", StringComparison.OrdinalIgnoreCase);

        private static bool IsOptionToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return false;

            token = token.Trim();
            return token.StartsWith("-", StringComparison.Ordinal);
        }

        private static bool TryGetOptionName(string token, out string name, out bool hasInlineValue)
        {
            name = string.Empty;
            hasInlineValue = false;

            if (!IsOptionToken(token))
                return false;

            token = token.Trim();

            // Strip leading '-' or '--'
            while (token.Length > 0 && token[0] == '-')
                token = token.Substring(1);

            if (token.Length == 0)
                return false;

            int eq = token.IndexOf('=');
            if (eq >= 0)
            {
                hasInlineValue = true;
                name = token.Substring(0, eq);
                return true;
            }

            name = token;
            return true;
        }

        private static bool TrySplitCommandAndOptions(string[] args, out string command, out string[] optionArgs)
        {
            command = string.Empty;
            optionArgs = Array.Empty<string>();

            if (args == null || args.Length == 0)
                return false;

            int cmdIndex = -1;

            for (int i = 0; i < args.Length; i++)
            {
                string token = (args[i] ?? string.Empty).Trim();
                if (token.Length == 0)
                    continue;

                if (token == "--")
                    break;

                if (IsOptionToken(token))
                {
                    if (TryGetOptionName(token, out string optName, out bool inlineVal))
                    {
                        // Skip the next token if this option expects a value and it wasn't provided inline.
                        if (!inlineVal && optionsWithValues.Contains(optName) && (i + 1) < args.Length)
                        {
                            i++; // skip value token
                        }
                    }
                    continue;
                }

                if (knownCommands.Contains(token))
                {
                    cmdIndex = i;
                    break;
                }
            }

            if (cmdIndex < 0)
                return false;

            command = (args[cmdIndex] ?? string.Empty).Trim();
            optionArgs = args.Where((_, idx) => idx != cmdIndex).ToArray();
            return command.Length > 0;
        }

        private static OutputFormat GetOutputFormat(ArgMap parsed)
        {
            if (parsed == null)
                return OutputFormat.Text;

            return parsed.Has("json") ? OutputFormat.Json : OutputFormat.Text;
        }

        private static void WriteJson(object value)
        {
            var sb = new StringBuilder(4096);
            JsonLite.WriteValue(sb, value, indent: 0, pretty: true);
            Console.WriteLine(sb.ToString());
        }

        /// <summary>
        /// Minimal JSON writer for .NET Framework 4.8 without external dependencies.
        /// Handles primitives, enums (as strings), dictionaries, IEnumerable, and POCO/anonymous objects.
        /// </summary>
        private static class JsonLite
        {
            private const int IndentSize = 2;

            public static void WriteValue(StringBuilder sb, object value, int indent, bool pretty)
            {
                if (value == null)
                {
                    sb.Append("null");
                    return;
                }

                // Strings / chars
                if (value is string s)
                {
                    WriteString(sb, s);
                    return;
                }
                if (value is char)
                {
                    WriteString(sb, value.ToString());
                    return;
                }

                // Booleans
                if (value is bool v)
                {
                    sb.Append(v ? "true" : "false");
                    return;
                }

                Type t = value.GetType();

                // Enums -> strings
                if (t.IsEnum)
                {
                    WriteString(sb, value.ToString());
                    return;
                }

                // Guid
                if (value is Guid guid)
                {
                    WriteString(sb, guid.ToString());
                    return;
                }

                // DateTime -> ISO 8601
                if (value is DateTime time)
                {
                    WriteString(sb, time.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
                    return;
                }

                // byte[] -> base64
                if (value is byte[] bytes)
                {
                    WriteString(sb, Convert.ToBase64String(bytes));
                    return;
                }

                // Numeric types
                if (IsNumericType(t))
                {
                    if (value is IFormattable formattable)
                        sb.Append(formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture));
                    else
                        sb.Append(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
                    return;
                }

                // Dictionaries
                if (value is System.Collections.IDictionary dict)
                {
                    WriteDictionary(sb, dict, indent, pretty);
                    return;
                }

                // Enumerables (arrays/lists)
                if (value is System.Collections.IEnumerable enumerable)
                {
                    WriteArray(sb, enumerable, indent, pretty);
                    return;
                }

                // Fallback: object properties (anonymous/POCO)
                WriteObject(sb, value, indent, pretty);
            }

            private static bool IsNumericType(Type t)
            {
                if (t == null)
                    return false;

                switch (Type.GetTypeCode(t))
                {
                    case TypeCode.Byte:
                    case TypeCode.SByte:
                    case TypeCode.Int16:
                    case TypeCode.UInt16:
                    case TypeCode.Int32:
                    case TypeCode.UInt32:
                    case TypeCode.Int64:
                    case TypeCode.UInt64:
                    case TypeCode.Single:
                    case TypeCode.Double:
                    case TypeCode.Decimal:
                        return true;
                    default:
                        return false;
                }
            }

            private static void WriteDictionary(StringBuilder sb, System.Collections.IDictionary dict, int indent, bool pretty)
            {
                sb.Append('{');
                bool first = true;

                foreach (System.Collections.DictionaryEntry entry in dict)
                {
                    string key = entry.Key == null ? string.Empty : entry.Key.ToString();

                    if (!first)
                        sb.Append(',');

                    if (pretty)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, indent + 1);
                    }

                    WriteString(sb, ToCamelCase(key));
                    sb.Append(pretty ? ": " : ":");
                    WriteValue(sb, entry.Value, indent + 1, pretty);

                    first = false;
                }

                if (!first && pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent);
                }

                sb.Append('}');
            }

            private static void WriteArray(StringBuilder sb, System.Collections.IEnumerable enumerable, int indent, bool pretty)
            {
                sb.Append('[');
                bool first = true;

                foreach (object item in enumerable)
                {
                    if (!first)
                        sb.Append(',');

                    if (pretty)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, indent + 1);
                    }

                    WriteValue(sb, item, indent + 1, pretty);

                    first = false;
                }

                if (!first && pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent);
                }

                sb.Append(']');
            }

            private static void WriteObject(StringBuilder sb, object obj, int indent, bool pretty)
            {
                sb.Append('{');

                var props = obj
                    .GetType()
                    .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                    .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                    .OrderBy(p => p.Name, StringComparer.Ordinal)
                    .ToArray();

                bool first = true;

                for (int i = 0; i < props.Length; i++)
                {
                    var p = props[i];

                    object val = null;
                    try
                    {
                        val = p.GetValue(obj, null);
                    }
                    catch
                    {
                        val = null;
                    }

                    if (!first)
                        sb.Append(',');

                    if (pretty)
                    {
                        sb.Append('\n');
                        AppendIndent(sb, indent + 1);
                    }

                    WriteString(sb, ToCamelCase(p.Name));
                    sb.Append(pretty ? ": " : ":");
                    WriteValue(sb, val, indent + 1, pretty);

                    first = false;
                }

                if (!first && pretty)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indent);
                }

                sb.Append('}');
            }

            private static void AppendIndent(StringBuilder sb, int indent)
            {
                for (int i = 0; i < indent * IndentSize; i++)
                    sb.Append(' ');
            }

            private static void WriteString(StringBuilder sb, string s)
            {
                sb.Append('\"');

                if (s != null)
                {
                    for (int i = 0; i < s.Length; i++)
                    {
                        char ch = s[i];
                        switch (ch)
                        {
                            case '\"': sb.Append("\\\""); break;
                            case '\\': sb.Append("\\\\"); break;
                            case '\b': sb.Append("\\b"); break;
                            case '\f': sb.Append("\\f"); break;
                            case '\n': sb.Append("\\n"); break;
                            case '\r': sb.Append("\\r"); break;
                            case '\t': sb.Append("\\t"); break;
                            default:
                                if (ch < 32)
                                {
                                    sb.Append("\\u");
                                    sb.Append(((int)ch).ToString("X4"));
                                }
                                else
                                {
                                    sb.Append(ch);
                                }
                                break;
                        }
                    }
                }

                sb.Append('\"');
            }

            private static string ToCamelCase(string name)
            {
                if (string.IsNullOrEmpty(name))
                    return name;

                if (name.Length == 1)
                    return name.ToLowerInvariant();

                // If already camelCase, leave as-is.
                if (char.IsLower(name[0]))
                    return name;

                return char.ToLowerInvariant(name[0]) + name.Substring(1);
            }
        }
        private static int Main(string[] args)
        {
            try
            {
                if (args == null || args.Length == 0)
                {
                    PrintHelp();
                    return ExitCodes.NoArgs;
                }

                // Global help/version without a command
                if (args.Length == 1)
                {
                    string only = (args[0] ?? string.Empty).Trim();
                    if (only.Length == 0 || IsHelpToken(only))
                    {
                        PrintHelp();
                        return ExitCodes.ShowedHelp;
                    }

                    if (IsVersionToken(only))
                    {
                        PrintVersion();
                        return ExitCodes.ShowedHelp;
                    }
                }

                // Find the command token even if the caller supplies global options before it, e.g.:
                //   dfu --vid 0x0483 --pid 0xDF11 list
                if (!TrySplitCommandAndOptions(args, out string command, out string[] optionArgs))
                {
                    // No recognizable command. If the caller asked for help/version, honor it.
                    if (args.Any(a => IsHelpToken(a)))
                    {
                        PrintHelp();
                        return ExitCodes.ShowedHelp;
                    }

                    if (args.Any(a => IsVersionToken(a)))
                    {
                        PrintVersion();
                        return ExitCodes.ShowedHelp;
                    }

                    // If the caller provided a non-option token, treat it as an unknown command for a friendlier error.
                    string maybeCommand = args.FirstOrDefault(a => !IsOptionToken(a) && !string.Equals(a, "--", StringComparison.Ordinal));
                    if (!string.IsNullOrWhiteSpace(maybeCommand))
                    {
                        Console.Error.WriteLine("ERROR: Unknown command: " + maybeCommand);
                        Console.Error.WriteLine();
                        PrintHelp();
                        return ExitCodes.InvalidArgument;
                    }

                    PrintHelp();
                    return ExitCodes.NoArgs;
                }

                // Parse all options (everything except the command token)
                var parsed = ArgMap.Parse(optionArgs);

                // Global version can be passed anywhere
                if (IsVersionToken(command) || optionArgs.Any(IsVersionToken) || parsed.Has("version") || parsed.Has("v"))
                {
                    PrintVersion();
                    return ExitCodes.ShowedHelp;
                }

                // Help can be passed anywhere:
                //   dfu list --help
                //   dfu --help list
                //   dfu help
                bool helpRequested =
                    IsHelpToken(command) ||
                    string.Equals(command, Commands.Help, StringComparison.OrdinalIgnoreCase) ||
                    optionArgs.Any(IsHelpToken) ||
                    parsed.Has("help") ||
                    parsed.Has("h");

                if (helpRequested)
                {
                    if (string.Equals(command, Commands.Help, StringComparison.OrdinalIgnoreCase))
                    {
                        // Support the common "dfu help <command>" pattern.
                        string helpFor = optionArgs.FirstOrDefault(a => knownCommands.Contains((a ?? string.Empty).Trim()) 
                            && !string.Equals(a, Commands.Help, StringComparison.OrdinalIgnoreCase));
                        if (!string.IsNullOrWhiteSpace(helpFor))
                            PrintCommandHelp(helpFor);
                        else
                            PrintHelp();
                    }
                    else if (IsHelpToken(command))
                    {
                        PrintHelp();
                    }
                    else
                    {
                        PrintCommandHelp(command);
                    }

                    return ExitCodes.ShowedHelp;
                }

                // Validate mutually-exclusive option combinations early for clearer errors.
                ValidateMutuallyExclusiveArguments(command, parsed);

                // Global-ish filters used by many commands
                // Default to STM32 DFU VID/PID unless caller requests otherwise.
                // Use --no-filter (or --all) to disable filtering.
                bool noFilter = parsed.GetBool("no-filter", defaultValue: false) || parsed.Has("all");

                ushort? vid = noFilter
                    ? (ushort?)null
                    : (parsed.GetUShortNullable("vid") ?? DfuDevice.DefaultVendorId);

                ushort? pid = noFilter
                    ? (ushort?)null
                    : (parsed.GetUShortNullable("pid") ?? DfuDevice.DefaultProductId);

                bool probe = parsed.GetBool("probe", defaultValue: true);
                if (parsed.Has("no-probe"))
                    probe = false;

                // If caller requests selection by serial/name, probing is required.
                string serialFilter = (parsed.GetString("serial") ?? string.Empty).Trim();
                string nameContainsFilter = (parsed.GetString("name-contains") ?? string.Empty).Trim();
                if ((serialFilter.Length > 0 || nameContainsFilter.Length > 0) && !probe)
                {
                    throw new ArgumentException("Options --serial and/or --name-contains require probing. Remove --no-probe (or pass --probe true).");
                }

                // Backend selection (optional). Defaults preserve existing behavior.
                UsbBackends allowedBackends = parsed.Has("backends")
                    ? ParseBackendsMask(parsed.GetString("backends"))
                    : UsbBackends.Auto;

                UsbBackends backendForPath = parsed.Has("backend")
                    ? ParseBackendSingle(parsed.GetString("backend"))
                    : UsbBackends.Auto;

                switch (command.ToLowerInvariant())
                {
                    case Commands.List:
                        return CmdList(parsed, vid, pid, probe, allowedBackends);

                    case Commands.Info:
                        return CmdInfo(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.Read:
                        return CmdRead(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.Write:
                        return CmdWrite(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.Erase:
                        return CmdErase(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.EraseAll:
                        return CmdEraseAll(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.Update:
                        return CmdUpdate(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.Reset:
                        return CmdReset(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.Regions:
                        return CmdRegions(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.Layout:
                        return CmdLayout(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.Unlock:
                    case Commands.RemoveReadProtection:
                        return CmdUnlock(parsed, vid, pid, probe, allowedBackends, backendForPath);

                    case Commands.Watch:
                        return CmdWatch(parsed, vid, pid, allowedBackends);

                    default:
                        Console.Error.WriteLine("Unknown command: " + command);
                        Console.Error.WriteLine();
                        PrintHelp();
                        return ExitCodes.InvalidArgument;
                }
            }
            catch (Exception ex) when (
                ex is ArgumentException ||
                ex is FormatException ||
                ex is OverflowException ||
                ex is InvalidOperationException)
            {
                Console.Error.WriteLine("ERROR: " + ex.Message);
                return ExitCodes.InvalidArgument;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERROR: " + ex.GetType().Name + ": " + ex.Message);
                Console.Error.WriteLine(ex.ToString());
                return ExitCodes.UnhandledException;
            }
        }

        #region Commands

        private static int CmdList(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends)
        {
            OutputFormat format = GetOutputFormat(parsed);

            var options = CreateDiscoveryOptions(vid, pid, probe, allowedBackends);
            var devices = DfuDeviceDiscovery.Enumerate(options);

            try
            {
                string serial = (parsed?.GetString("serial") ?? string.Empty).Trim();
                string nameContains = (parsed?.GetString("name-contains") ?? string.Empty).Trim();
                bool filterUsed = serial.Length > 0 || nameContains.Length > 0;

                var view = devices;
                if (filterUsed)
                {
                    if (!probe)
                        throw new ArgumentException("Options --serial and/or --name-contains require probing. Remove --no-probe (or pass --probe true).");

                    if (serial.Length > 0)
                    {
                        view = view
                            .Where(d => string.Equals(((d.SerialNumber ?? string.Empty).Trim()), serial, StringComparison.OrdinalIgnoreCase))
                            .ToList();
                    }

                    if (nameContains.Length > 0)
                    {
                        view = view
                            .Where(d =>
                            {
                                string dn = d.DisplayName ?? string.Empty;
                                string pn = d.ProductName ?? string.Empty;
                                string sn = d.SerialNumber ?? string.Empty;
                                string dp = d.DevicePath ?? string.Empty;

                                return dn.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0
                                    || pn.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0
                                    || sn.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0
                                    || dp.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0;
                            })
                            .ToList();
                    }
                }

                if (format == OutputFormat.Json)
                {
                    var payload = new
                    {
                        platform = GetPlatformLabel(),
                        allowedBackends = allowedBackends == UsbBackends.Auto ? "Auto (platform default)" : allowedBackends.ToString(),
                        totalFound = devices.Count,
                        matched = view.Count,
                        devices = view.Select((d, i) => new
                        {
                            index = i,
                            backend = d.BackendUsed,
                            vendorId = d.VendorId,
                            productId = d.ProductId,
                            vendorIdHex = d.VendorId.HasValue ? ("0x" + d.VendorId.Value.ToString("X4")) : null,
                            productIdHex = d.ProductId.HasValue ? ("0x" + d.ProductId.Value.ToString("X4")) : null,
                            displayName = d.DisplayName,
                            productName = d.ProductName,
                            serialNumber = d.SerialNumber,
                            devicePath = d.DevicePath,
                        }).ToList(),
                    };

                    WriteJson(payload);
                    return ExitCodes.Success;
                }

                Console.WriteLine("Platform: " + GetPlatformLabel());
                Console.WriteLine("Backends: " + (allowedBackends == UsbBackends.Auto ? "Auto (platform default)" : allowedBackends.ToString()));
                Console.WriteLine("Devices found: " + devices.Count);
                if (filterUsed)
                    Console.WriteLine("Devices matching filters: " + view.Count);
                Console.WriteLine();

                if (devices.Count == 0)
                {
                    Console.WriteLine("No devices found.");
                    PrintLinuxNotesIfNeeded();
                    return ExitCodes.Success;
                }

                if (filterUsed && view.Count == 0)
                {
                    Console.WriteLine("No devices matched the requested filters.");
                    return ExitCodes.Success;
                }

                // Print a simple table (index is relative to the currently listed rows)
                Console.WriteLine("#  Backend   VID   PID   Display Name                          Serial            Device Path");
                Console.WriteLine("-- -------- ----- ----- ------------------------------------- ---------------- ----------------------------------------");

                for (int i = 0; i < view.Count; i++)
                {
                    var d = view[i];
                    string vidStr = d.VendorId.HasValue ? "0x" + d.VendorId.Value.ToString("X4") : "----";
                    string pidStr = d.ProductId.HasValue ? "0x" + d.ProductId.Value.ToString("X4") : "----";

                    string name = (d.DisplayName ?? string.Empty).Trim();
                    if (name.Length > 37) name = name.Substring(0, 34) + "...";

                    string sn = (d.SerialNumber ?? string.Empty).Trim();
                    if (sn.Length == 0) sn = "-";
                    if (sn.Length > 16) sn = sn.Substring(0, 13) + "...";

                    Console.WriteLine(
                        i.ToString().PadLeft(2) + " " +
                        d.BackendUsed.ToString().PadRight(8) + " " +
                        vidStr.PadRight(5) + " " +
                        pidStr.PadRight(5) + " " +
                        name.PadRight(37) + " " +
                        sn.PadRight(16) + " " +
                        (d.DevicePath ?? string.Empty));
                }

                Console.WriteLine();
                Console.WriteLine("Tip: use '" + appName + " info --index N', '" + appName + " info --path <devicePath>', or '" + appName + " info --serial <serial>'");
                Console.WriteLine("     For scripting, prefer: --serial, or --only/--first with additional filters (see --help).");

                return ExitCodes.Success;
            }
            finally
            {
                // Ensure we dispose the unopened device objects (they own transport objects).
                foreach (var d in devices)
                    d.Dispose();
            }
        }

        private static int CmdInfo(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            OutputFormat format = GetOutputFormat(parsed);

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();

                if (format == OutputFormat.Json)
                {
                    List<string> regionNames;
                    try
                    {
                        regionNames = device.GetMemoryRegionNames()?.ToList();
                    }
                    catch
                    {
                        // Some devices/backends may not support querying regions; keep JSON stable.
                        regionNames = null;
                    }

                    var payload = new
                    {
                        backend = device.BackendUsed,
                        vendorId = device.VendorId,
                        productId = device.ProductId,
                        vendorIdHex = device.VendorId.HasValue ? ("0x" + device.VendorId.Value.ToString("X4")) : null,
                        productIdHex = device.ProductId.HasValue ? ("0x" + device.ProductId.Value.ToString("X4")) : null,
                        displayName = device.DisplayName,
                        productName = device.ProductName,
                        serialNumber = device.SerialNumber,
                        devicePath = device.DevicePath,
                        memoryRegionNames = regionNames,
                    };

                    WriteJson(payload);
                    return ExitCodes.Success;
                }

                Console.WriteLine(device.ToString());

                // Print a few common properties explicitly as well
                Console.WriteLine();
                Console.WriteLine("Backend      : " + device.BackendUsed);
                Console.WriteLine("VID/PID     : " +
                    (device.VendorId.HasValue ? ("0x" + device.VendorId.Value.ToString("X4")) : "----") + "/" +
                    (device.ProductId.HasValue ? ("0x" + device.ProductId.Value.ToString("X4")) : "----"));
                Console.WriteLine("ProductName  : " + device.ProductName);
                Console.WriteLine("SerialNumber : " + device.SerialNumber);
                Console.WriteLine("DevicePath   : " + device.DevicePath);
            }

            return ExitCodes.Success;
        }

        private static int CmdRead(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            string outFile = parsed.GetString("out");
            if (string.IsNullOrWhiteSpace(outFile))
            {
                Console.Error.WriteLine("Missing required option: --out <file>");
                return ExitCodes.InvalidArgument;
            }

            uint addr = parsed.GetUInt32("addr");
            int len = parsed.GetInt32("len");
            if (len <= 0)
            {
                Console.Error.WriteLine("--len must be > 0");
                return ExitCodes.InvalidArgument;
            }

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();

                IEnumerable<byte> seq = device.ReadMemory(addr, len);
                byte[] data = seq as byte[] ?? seq.ToArray();

                File.WriteAllBytes(outFile, data);

                Console.WriteLine();
                Console.WriteLine("Read " + data.Length + " bytes from 0x" + addr.ToString("X8") + " -> " + outFile);
            }

            return ExitCodes.Success;
        }

        private static int CmdWrite(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            string inFile = parsed.GetString("in");
            if (string.IsNullOrWhiteSpace(inFile))
            {
                Console.Error.WriteLine("Missing required option: --in <file>");
                return ExitCodes.InvalidArgument;
            }

            if (!File.Exists(inFile))
            {
                Console.Error.WriteLine("Input file not found: " + inFile);
                return ExitCodes.InvalidArgument;
            }

            uint addr = parsed.GetUInt32("addr");
            byte[] data = File.ReadAllBytes(inFile);

            Console.WriteLine("Input size: " + data.Length + " bytes");
            Console.WriteLine("NOTE: write does NOT erase. Use 'erase' or 'update' if needed.");

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();
                device.WriteMemory(data, addr);
            }

            Console.WriteLine();
            Console.WriteLine("Write complete.");
            return ExitCodes.Success;
        }

        private static int CmdEraseAll(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            Console.WriteLine("WARNING: This will erase the entire device flash.");
            if (!parsed.GetBool("yes", defaultValue: false))
            {
                Console.WriteLine("Refusing to proceed without --yes.");
                return ExitCodes.InvalidArgument;
            }

            // --mass-erase (default true for erase-all) uses single mass erase command
            // --no-mass-erase uses block-by-block erase (slower but works on some devices)
            if (parsed.Has("mass-erase") && parsed.Has("no-mass-erase"))
            {
                Console.Error.WriteLine("Options --mass-erase and --no-mass-erase are mutually exclusive.");
                return ExitCodes.InvalidArgument;
            }

            bool preferMassErase = !parsed.Has("no-mass-erase") && parsed.GetBool("mass-erase", defaultValue: true);

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();
                device.PreferMassEraseForFullErase = preferMassErase;
                device.EraseAllFlash();
            }

            Console.WriteLine();
            Console.WriteLine("Erase-all complete" + (preferMassErase ? " (mass erase)." : " (block-by-block)."));
            return ExitCodes.Success;
        }

        private static int CmdErase(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            if (!parsed.GetBool("yes", defaultValue: false))
            {
                Console.WriteLine("WARNING: This will erase one or more flash blocks.");
                Console.WriteLine("Refusing to proceed without --yes.");
                return ExitCodes.InvalidArgument;
            }

            // Accept either --start/--end OR --addr/--len (mutually exclusive)
            bool hasStart = parsed.Has("start");
            bool hasEnd = parsed.Has("end");
            bool hasAddr = parsed.Has("addr");
            bool hasLen = parsed.Has("len");

            bool usesStartEnd = hasStart || hasEnd;
            bool usesAddrLen = hasAddr || hasLen;

            if (usesStartEnd && usesAddrLen)
            {
                Console.Error.WriteLine("Provide either --start/--end OR --addr/--len (not both).");
                return ExitCodes.InvalidArgument;
            }

            uint start;
            uint end;

            if (usesStartEnd)
            {
                if (!hasStart || !hasEnd)
                {
                    Console.Error.WriteLine("When using --start/--end, both options are required.");
                    return ExitCodes.InvalidArgument;
                }

                start = parsed.GetUInt32("start");
                end = parsed.GetUInt32("end");

                // Validate range
                if (end < start)
                {
                    Console.Error.WriteLine("Invalid range: --end (0x" + end.ToString("X8") +
                        ") must be >= --start (0x" + start.ToString("X8") + ")");
                    return ExitCodes.InvalidArgument;
                }
            }
            else if (usesAddrLen)
            {
                if (!hasAddr || !hasLen)
                {
                    Console.Error.WriteLine("When using --addr/--len, both options are required.");
                    return ExitCodes.InvalidArgument;
                }

                start = parsed.GetUInt32("addr");
                int len = parsed.GetInt32("len");
                if (len <= 0)
                {
                    Console.Error.WriteLine("--len must be > 0");
                    return ExitCodes.InvalidArgument;
                }

                // end = start + len - 1 (checked)
                end = checked(start + (uint)len - 1u);
            }
            else
            {
                Console.Error.WriteLine("For range erase, provide either --start/--end or --addr/--len.");
                return ExitCodes.InvalidArgument;
            }

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();
                device.EraseFlashBlocks(start, end);
            }

            Console.WriteLine();
            Console.WriteLine("Erase complete: 0x" + start.ToString("X8") + "..0x" + end.ToString("X8"));
            return ExitCodes.Success;
        }

        private static int CmdUpdate(ArgMap parsed, ushort? vid, ushort? pid, bool probe,
            UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            string inFile = parsed.GetString("in");
            if (string.IsNullOrWhiteSpace(inFile))
            {
                Console.Error.WriteLine("Missing required option: --in <file>");
                return ExitCodes.InvalidArgument;
            }

            if (!File.Exists(inFile))
            {
                Console.Error.WriteLine("Input file not found: " + inFile);
                return ExitCodes.InvalidArgument;
            }

            bool eraseAll = parsed.GetBool("erase-all", defaultValue: false);

            if (parsed.Has("mass-erase") && parsed.Has("no-mass-erase"))
            {
                Console.Error.WriteLine("Options --mass-erase and --no-mass-erase are mutually exclusive.");
                return ExitCodes.InvalidArgument;
            }

            if (parsed.Has("verify") && parsed.Has("no-verify"))
            {
                Console.Error.WriteLine("Options --verify and --no-verify are mutually exclusive.");
                return ExitCodes.InvalidArgument;
            }

            // default true when erasing all
            bool preferMassErase = !parsed.Has("no-mass-erase") && parsed.GetBool("mass-erase", defaultValue: true);

            bool verify = parsed.GetBool("verify", defaultValue: true);
            if (parsed.Has("no-verify"))
                verify = false;

            uint? addr = parsed.GetUInt32Nullable("addr");

            byte[] data = File.ReadAllBytes(inFile);

            Console.WriteLine("Input size : " + data.Length + " bytes");
            Console.WriteLine("Erase all  : " + eraseAll + (eraseAll ? (preferMassErase ? " (mass erase)" : " (block-by-block)") : ""));
            Console.WriteLine("Verify     : " + verify);
            Console.WriteLine("Start addr : " + (addr.HasValue ? ("0x" + addr.Value.ToString("X8")) : "(default from layout)"));

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();
                device.PreferMassEraseForFullErase = preferMassErase;
                device.UpdateFirmware(data, eraseAllFlash: eraseAll, verify: verify, startAddress: addr);
            }

            Console.WriteLine();
            Console.WriteLine("Update complete.");
            return ExitCodes.Success;
        }

        private static int CmdReset(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            Console.WriteLine("NOTE: reset exits DFU mode and attempts to jump to the application.");

            uint? addr = parsed.GetUInt32Nullable("addr");
            if (addr.HasValue)
                Console.WriteLine("Jump addr : 0x" + addr.Value.ToString("X8"));

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();
                device.ExitDfuMode(addr);
            }

            Console.WriteLine("Reset command sent.");
            return ExitCodes.Success;
        }

        private static int CmdRegions(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            OutputFormat format = GetOutputFormat(parsed);
            bool unique = parsed.GetBool("unique", defaultValue: false);

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();

                var names = device.GetMemoryRegionNames() ?? new List<string>();

                // Normalize / de-duplicate if requested.
                List<string> finalNames;
                if (!unique)
                {
                    finalNames = names
                        .Select(n => (n ?? string.Empty).Trim())
                        .Select(n => n.Length == 0 ? "(unnamed)" : n)
                        .ToList();
                }
                else
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    finalNames = new List<string>();
                    foreach (var n0 in names)
                    {
                        string n = (n0 ?? string.Empty).Trim();
                        if (n.Length == 0)
                            n = "(unnamed)";

                        if (seen.Add(n))
                            finalNames.Add(n);
                    }
                }

                if (format == OutputFormat.Json)
                {
                    var payload = new
                    {
                        unique,
                        regions = finalNames,
                    };
                    WriteJson(payload);
                    return ExitCodes.Success;
                }

                Console.WriteLine("Memory regions reported by device:");
                if (finalNames.Count == 0)
                {
                    Console.WriteLine("  (none reported)");
                    return ExitCodes.Success;
                }

                for (int i = 0; i < finalNames.Count; i++)
                {
                    Console.WriteLine("  " + i.ToString().PadLeft(2) + "  " + finalNames[i]);
                }

                Console.WriteLine();
                Console.WriteLine("Tip: use '" + appName + " layout --region \"Internal Flash\" --blocks' to inspect block sizes/permissions.");
            }

            return ExitCodes.Success;
        }

        private static int CmdLayout(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            OutputFormat format = GetOutputFormat(parsed);

            string region = parsed.GetString("region");

            if (!string.IsNullOrWhiteSpace(region) && parsed.Has("all-layouts"))
            {
                Console.Error.WriteLine("Options --region and --all-layouts are mutually exclusive.");
                return ExitCodes.InvalidArgument;
            }

            bool showBlocks = parsed.GetBool("blocks", defaultValue: false) || parsed.GetBool("details", defaultValue: false);
            bool showAll = parsed.GetBool("all-layouts", defaultValue: false) || string.IsNullOrWhiteSpace(region);

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();

                if (!showAll)
                {
                    var layout = device.GetMemoryRegionLayout(region);

                    if (format == OutputFormat.Json)
                    {
                        WriteJson(new
                        {
                            region,
                            layout = ToJsonLayout(layout, showBlocks),
                        });
                        return ExitCodes.Success;
                    }

                    PrintLayout(layout, showBlocks);
                    return ExitCodes.Success;
                }

                var layouts = device.GetMemoryRegions() ?? new List<MemoryLayout>();

                if (format == OutputFormat.Json)
                {
                    WriteJson(new
                    {
                        count = layouts.Count,
                        layouts = layouts.Select(l => ToJsonLayout(l, showBlocks)).ToList(),
                    });
                    return ExitCodes.Success;
                }

                if (layouts.Count == 0)
                {
                    Console.WriteLine("No DFUse memory layouts were reported by the device.");
                    return ExitCodes.Success;
                }

                Console.WriteLine("DFUse memory layouts (" + layouts.Count + "):");
                Console.WriteLine();

                for (int i = 0; i < layouts.Count; i++)
                {
                    Console.WriteLine("[" + i + "] " + (layouts[i].Name ?? string.Empty));
                    PrintLayout(layouts[i], showBlocks);
                    if (i != layouts.Count - 1)
                        Console.WriteLine();
                }
            }

            return ExitCodes.Success;
        }

        private static int CmdUnlock(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            Console.WriteLine("WARNING: This will remove read-out protection, mass erase flash, and reset the device.");
            Console.WriteLine("         After reset, the device may leave DFU mode and re-enumerate differently.");

            if (!parsed.GetBool("yes", defaultValue: false))
            {
                Console.WriteLine("Refusing to proceed without --yes.");
                return ExitCodes.InvalidArgument;
            }

            using (var device = ResolveDevice(parsed, vid, pid, probe, allowedBackends, backendForPath))
            {
                AttachConsoleProgress(device, parsed);
                ApplyDeviceOptions(device, parsed);

                device.Open();

                try
                {
                    device.RemoveReadProtection();
                    Console.WriteLine("Remove read protection operation complete (device reset expected).");
                }
                catch (DfuTransportException ex)
                {
                    // The XML docs note that a transport error state is expected after this operation due to reset.
                    Console.WriteLine("Device reset caused transport error (expected): " + ex.Message);
                }
            }

            Console.WriteLine();
            Console.WriteLine("Done.");
            return ExitCodes.Success;
        }

        private static int CmdWatch(ArgMap parsed, ushort? vid, ushort? pid, UsbBackends allowedBackends)
        {
            int intervalMs = parsed.GetInt32("interval-ms", defaultValue: 1000);
            if (intervalMs < 100)
                intervalMs = 100;

            bool probeOnArrival = parsed.GetBool("probe-on-arrival", defaultValue: true);

            Console.WriteLine("Platform: " + GetPlatformLabel());
            Console.WriteLine("Backends: " + (allowedBackends == UsbBackends.Auto ? "Auto (platform default)" : allowedBackends.ToString()));
            Console.WriteLine("Watching for DFU devices (poll interval: " + intervalMs + " ms) ...");
            Console.WriteLine("Press Ctrl+C to stop.");
            Console.WriteLine();

            // Configure discovery defaults to apply VID/PID filtering and probe setting
            DfuDeviceDiscovery.ConfigureDefaults(opts =>
            {
                opts.VendorId = vid;
                opts.ProductId = pid;
                opts.AllowedBackends = allowedBackends;
                opts.ProbeDeviceInfo = probeOnArrival;
            });

            var pollInterval = TimeSpan.FromMilliseconds(intervalMs);

            using (var watcher = new DfuDeviceWatcher(pollInterval))
            using (var quit = new ManualResetEvent(false))
            {
                watcher.DeviceArrived += (s, e) =>
                {
                    var d = e.Device;
                    Console.WriteLine("[+] Arrived : " + d.DisplayName + " | " + d.DevicePath);
                    d.Dispose(); // unopened snapshot device; dispose transport resources
                };

                watcher.DeviceRemoved += (s, e) =>
                {
                    Console.WriteLine("[-] Removed : " + e.DevicePath);
                };

                Console.CancelKeyPress += (s, e) =>
                {
                    e.Cancel = true;
                    quit.Set();
                };

                watcher.Start();
                quit.WaitOne();
                watcher.Stop();
            }

            return ExitCodes.Success;
        }

        #endregion

        #region Helpers

        private static void ValidateMutuallyExclusiveArguments(string command, ArgMap parsed)
        {
            if (parsed == null)
                return;

            // Mutually-exclusive toggles / overrides
            if (parsed.Has("probe") && parsed.Has("no-probe"))
                throw new ArgumentException("Options --probe and --no-probe are mutually exclusive.");

            if ((parsed.Has("no-filter") || parsed.Has("all")) && (parsed.Has("vid") || parsed.Has("pid")))
                throw new ArgumentException("Options --no-filter/--all are mutually exclusive with --vid/--pid.");

            if (parsed.Has("mass-erase-timeout-ms") && parsed.Has("mass-erase-timeout-s"))
                throw new ArgumentException("Options --mass-erase-timeout-ms and --mass-erase-timeout-s are mutually exclusive. Choose one unit.");

            string path = parsed.GetString("path");
            bool hasPath = !string.IsNullOrWhiteSpace(path);

            // --backend only makes sense with --path
            if (parsed.Has("backend") && !hasPath)
                throw new ArgumentException("Option --backend is only valid when selecting a device with --path.");

            // Device selection modes are mutually exclusive for commands that open a device.
            string cmd = (command ?? string.Empty).Trim();
            bool usesDevice = !(cmd.Equals(Commands.List, StringComparison.OrdinalIgnoreCase)
                             || cmd.Equals(Commands.Watch, StringComparison.OrdinalIgnoreCase)
                             || cmd.Equals(Commands.Help, StringComparison.OrdinalIgnoreCase));

            if (usesDevice)
            {
                // hasPath computed above
                bool hasIndex = parsed.Has("index");
                bool hasOnly = parsed.Has("only");
                bool hasFirst = parsed.Has("first");

                int modeCount = (hasIndex ? 1 : 0) + (hasOnly ? 1 : 0) + (hasFirst ? 1 : 0);
                if (modeCount > 1)
                    throw new ArgumentException("Options --index, --only, and --first are mutually exclusive. Choose only one.");

                if (hasPath)
                {
                    if (hasIndex || hasOnly || hasFirst || parsed.Has("serial") || parsed.Has("name-contains"))
                        throw new ArgumentException("Option --path is mutually exclusive with --index/--only/--first/--serial/--name-contains.");
                }
            }

            // Command-specific mutually exclusive options are validated in the command handlers.
        }


        private static DfuDiscoveryOptions CreateDiscoveryOptions(ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends)
        {
            return new DfuDiscoveryOptions
            {
                VendorId = vid,
                ProductId = pid,
                AllowedBackends = allowedBackends,
                ProbeDeviceInfo = probe
            };
        }

        private static DfuDevice ResolveDevice(ArgMap parsed, ushort? vid, ushort? pid, bool probe, UsbBackends allowedBackends, UsbBackends backendForPath)
        {
            string path = parsed.GetString("path");
            bool hasPath = !string.IsNullOrWhiteSpace(path);

            bool hasIndex = parsed.Has("index");
            bool selectOnly = parsed.Has("only");
            bool selectFirst = parsed.Has("first");

            int modeCount = (hasIndex ? 1 : 0) + (selectOnly ? 1 : 0) + (selectFirst ? 1 : 0);
            if (modeCount > 1)
                throw new ArgumentException("Options --index, --only, and --first are mutually exclusive. Choose only one.");

            string serial = (parsed.GetString("serial") ?? string.Empty).Trim();
            string nameContains = (parsed.GetString("name-contains") ?? string.Empty).Trim();
            bool hasMatchFilters = serial.Length > 0 || nameContains.Length > 0;

            if (hasPath)
            {
                if (hasIndex || selectOnly || selectFirst || hasMatchFilters)
                    throw new ArgumentException("When using --path, do not also specify --index/--only/--first/--serial/--name-contains.");

                return new DfuDevice(path, backendForPath, probeDeviceInfo: false);
            }

            if (hasMatchFilters && !probe)
                throw new ArgumentException("Options --serial and/or --name-contains require probing. Remove --no-probe (or pass --probe true).");

            var options = CreateDiscoveryOptions(vid, pid, probe, allowedBackends);
            var devices = DfuDeviceDiscovery.Enumerate(options);

            try
            {
                var candidates = devices;

                // Apply match filters first so that --index applies to the filtered list.
                if (serial.Length > 0)
                {
                    candidates = candidates
                        .Where(d => string.Equals(((d.SerialNumber ?? string.Empty).Trim()), serial, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }

                if (nameContains.Length > 0)
                {
                    candidates = candidates
                        .Where(d =>
                        {
                            string dn = d.DisplayName ?? string.Empty;
                            string pn = d.ProductName ?? string.Empty;
                            string sn = d.SerialNumber ?? string.Empty;
                            string dp = d.DevicePath ?? string.Empty;

                            return dn.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0
                                || pn.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0
                                || sn.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0
                                || dp.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0;
                        })
                        .ToList();
                }

                DfuDevice selected = null;

                if (hasIndex)
                {
                    int index = parsed.GetInt32("index");
                    if (index < 0)
                        throw new ArgumentOutOfRangeException("index", "index must be >= 0");

                    if (index >= candidates.Count)
                        throw new ArgumentOutOfRangeException("index",
                            "index " + index + " is out of range (found " + candidates.Count + " matching devices). Use 'list' to see devices.");

                    selected = candidates[index];
                }
                else if (selectOnly)
                {
                    if (candidates.Count != 1)
                        throw new ArgumentException("Expected exactly 1 matching device for --only, but found " 
                            + candidates.Count + ". Use 'list' (optionally with filters) to see devices.");

                    selected = candidates[0];
                }
                else if (selectFirst)
                {
                    if (candidates.Count == 0)
                        throw new ArgumentException("No matching devices found for --first. Use 'list' to see devices.");

                    selected = candidates[0];
                }
                else if (hasMatchFilters)
                {
                    if (candidates.Count == 0)
                        throw new ArgumentException("No devices matched the requested filters. Use 'list' to see devices.");

                    if (candidates.Count > 1)
                        throw new ArgumentException("Multiple devices matched the requested filters (" + candidates.Count + "). Add --index N, --first, or --only.");

                    selected = candidates[0];
                }
                else
                {
                    throw new ArgumentException("Device not specified. Provide --path <devicePath>, --index N, --serial <serial>, or use --only/--first with additional filters.");
                }

                // Keep the selected device, dispose the others.
                foreach (var d in devices)
                {
                    if (!object.ReferenceEquals(d, selected))
                        d.Dispose();
                }

                return selected;
            }
            catch
            {
                // Ensure all devices are disposed on any exception
                foreach (var d in devices)
                    d.Dispose();
                throw;
            }
        }

        private static void ApplyDeviceOptions(DfuDevice device, ArgMap parsed)
        {
            if (device == null || parsed == null)
                return;

            int? timeoutMs = parsed.GetInt32Nullable("mass-erase-timeout-ms");
            int? timeoutS = parsed.GetInt32Nullable("mass-erase-timeout-s");

            if (timeoutMs.HasValue && timeoutS.HasValue)
                throw new ArgumentException("Options --mass-erase-timeout-ms and --mass-erase-timeout-s are mutually exclusive. Choose one unit.");

            if (timeoutMs.HasValue)
            {
                if (timeoutMs.Value <= 0)
                    throw new ArgumentOutOfRangeException("mass-erase-timeout-ms", "Timeout must be > 0.");
                device.MassEraseTimeout = TimeSpan.FromMilliseconds(timeoutMs.Value);
            }
            else if (timeoutS.HasValue)
            {
                if (timeoutS.Value <= 0)
                    throw new ArgumentOutOfRangeException("mass-erase-timeout-s", "Timeout must be > 0.");
                device.MassEraseTimeout = TimeSpan.FromSeconds(timeoutS.Value);
            }
        }

        private static void AttachConsoleProgress(DfuDevice device, ArgMap parsed)
        {
            bool quiet = parsed.GetBool("quiet", defaultValue: false);
            if (quiet)
                return;

            var reporter = new ConsoleProgressReporter();
            device.ProgressChanged += reporter.OnProgress;
            // No need for ProcessExit handler - the using block handles disposal
        }

        private static void PrintLayout(MemoryLayout layout, bool showBlocks)
        {
            if (layout == null)
            {
                Console.WriteLine("  (null layout)");
                return;
            }

            Console.WriteLine("  Name     : " + (layout.Name ?? string.Empty));
            Console.WriteLine("  Start    : 0x" + layout.StartAddress.ToString("X8"));
            Console.WriteLine("  End      : 0x" + layout.EndAddress.ToString("X8"));
            Console.WriteLine("  Size     : " + layout.Size + " bytes");
            Console.WriteLine("  Span     : " + layout.AddressSpan + " bytes");
            Console.WriteLine("  Blocks   : " + (layout.Blocks?.Count ?? 0));
            Console.WriteLine("  Fallback : " + layout.IsFallbackLayout);

            if (!showBlocks || layout.Blocks == null)
                return;

            Console.WriteLine();
            Console.WriteLine("  #  Start       End         Size (B)     Permissions");
            Console.WriteLine("  -- ---------- ---------- ----------- ----------------");

            for (int i = 0; i < layout.Blocks.Count; i++)
            {
                var b = layout.Blocks[i];
                uint start = b.StartAddress;
                if (b.Size <= 0)
                {
                    Console.WriteLine("N/A");
                    continue;
                }
                uint end = start + b.Size - 1u;

                Console.WriteLine(
                    "  " + i.ToString().PadLeft(2) + " " +
                    ("0x" + start.ToString("X8")).PadRight(10) + " " +
                    ("0x" + end.ToString("X8")).PadRight(10) + " " +
                    b.Size.ToString().PadLeft(11) + " " +
                    b.Permissions.ToString());
            }
        }

        private static object ToJsonLayout(MemoryLayout layout, bool includeBlocks)
        {
            if (layout == null)
                return null;

            object blocks = null;
            if (includeBlocks && layout.Blocks != null)
            {
                blocks = layout.Blocks.Select((b, i) => new
                {
                    index = i,
                    startAddress = b.StartAddress,
                    endAddress = b.Size > 0 ? (uint?)(b.StartAddress + b.Size - 1u) : null,
                    size = b.Size,
                    permissions = b.Permissions,
                }).ToList();
            }

            return new
            {
                name = layout.Name,
                startAddress = layout.StartAddress,
                endAddress = layout.EndAddress,
                size = layout.Size,
                addressSpan = layout.AddressSpan,
                blockCount = layout.Blocks?.Count ?? 0,
                isFallbackLayout = layout.IsFallbackLayout,
                blocks = blocks,
            };
        }


        private static UsbBackends ParseBackendSingle(string value)
        {
            UsbBackends mask = ParseBackendsMask(value);

            if (mask == UsbBackends.Auto)
                return UsbBackends.Auto;

            // Must be exactly one backend flag (WinUsb / StTub30 / LibUsb).
            // Reject composite values such as All / WindowsNative / WinUsb|LibUsb.
            ulong bits = (ulong)Convert.ToInt64(mask);
            if (bits == 0 || (bits & (bits - 1UL)) != 0UL)
                throw new ArgumentException("Invalid --backend value (must be a single backend): " + value);

            return mask;
        }

        private static UsbBackends ParseBackendsMask(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return UsbBackends.Auto;

            value = value.Trim();

            // numeric mask
            if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(value.Substring(2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int hex))
                    return (UsbBackends)hex;
            }
            if (int.TryParse(value, out int dec))
                return (UsbBackends)dec;

            var parts = value
                .Split(separator, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => p.Length > 0)
                .ToArray();

            if (parts.Length == 0)
                return UsbBackends.Auto;

            UsbBackends mask = 0;
            bool sawAuto = false;

            foreach (var p in parts)
            {
                string key = p.ToLowerInvariant();
                switch (key)
                {
                    case "auto":
                    case "default":
                        sawAuto = true;
                        break;

                    case "all":
                        mask |= UsbBackends.All;
                        break;

                    case "windows":
                    case "windowsnative":
                    case "native":
                        mask |= UsbBackends.WindowsNative;
                        break;

                    case "winusb":
                    case "win":
                        mask |= UsbBackends.WinUsb;
                        break;

                    case "sttub30":
                    case "st":
                        mask |= UsbBackends.StTub30;
                        break;

                    case "libusb":
                    case "lib":
                        mask |= UsbBackends.LibUsb;
                        break;

                    default:
                        // Try enum parse as a fallback (supports "WinUsb" or "WinUsb,LibUsb")
                        if (Enum.TryParse<UsbBackends>(p, ignoreCase: true, out var parsed))
                            mask |= parsed;
                        else
                            throw new ArgumentException("Invalid backend value: " + p);
                        break;
                }
            }

            if (mask == 0 && sawAuto)
                return UsbBackends.Auto;

            return mask;
        }

        private static string GetPlatformLabel()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return "Windows";
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                return "Linux";
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return "macOS";
            return "Unknown";
        }

        private static void PrintLinuxNotesIfNeeded()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                return;

            Console.WriteLine();
            Console.WriteLine("Linux notes:");
            Console.WriteLine("  - Ensure libusb-1.0 is installed (runtime): e.g. 'sudo apt-get install libusb-1.0-0'");
            Console.WriteLine("  - Ensure you have permissions for the DFU device (udev rule or run with sudo).");
            Console.WriteLine("  - The device must be in DFU mode (STM32 BOOT0 or DFU jump).");
        }

        #endregion

        #region Help

        private static void PrintVersion()
        {
            var asm = Assembly.GetExecutingAssembly();
            var ver = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                      ?? asm.GetName().Version.ToString(3);
            Console.WriteLine($"{appName} v{ver}");
        }

        private static void PrintCommandHelp(string command)
        {
            switch (command.ToLowerInvariant())
            {
                case Commands.List:
                    Console.WriteLine($"{appName} list - List DFU devices\n");
                    Console.WriteLine($"Usage: {appName} list [options]\n");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --vid 0x0483           Filter by vendor ID");
                    Console.WriteLine("  --pid 0xdf11           Filter by product ID");
                    Console.WriteLine("  --no-filter | --all    Disable VID/PID filtering");
                    Console.WriteLine("  --probe                Probe device strings (default: true)");
                    Console.WriteLine("  --no-probe             Skip probing device strings");
                    Console.WriteLine("  --serial <serial>      Filter to devices with an exact serial match");
                    Console.WriteLine("  --name-contains <text> Filter by display/product name (requires --probe)");
                    Console.WriteLine("  --backends <mask>      Backend mask: auto|all|winusb|sttub30|libusb (comma/| separated)");
                    Console.WriteLine("  --json                 Output JSON");
                    break;


                case Commands.Info:
                    Console.WriteLine($"{appName} info - Show detailed device information\n");
                    Console.WriteLine($"Usage: {appName} info <device> [options]\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (symbolic link)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --json                 Output JSON");
                    break;


                case Commands.Read:
                    Console.WriteLine($"{appName} read - Read memory from device\n");
                    Console.WriteLine($"Usage: {appName} read <device> --addr 0xXXXXXXXX --len N --out file.bin\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (alternative to --index)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --addr 0xXXXX          Start address (hex with 0x prefix)");
                    Console.WriteLine("  --len N                Number of bytes to read (> 0)");
                    Console.WriteLine("  --out <file>           Output file path");
                    break;


                case Commands.Write:
                    Console.WriteLine($"{appName} write - Write data to flash (must be erased first)\n");
                    Console.WriteLine($"Usage: {appName} write <device> --addr 0xXXXXXXXX --in file.bin\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (alternative to --index)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --addr 0xXXXX          Start address (hex with 0x prefix)");
                    Console.WriteLine("  --in <file>            Input file path");
                    break;


                case Commands.Erase:
                    Console.WriteLine($"{appName} erase - Erase flash blocks in a range\n");
                    Console.WriteLine($"Usage: {appName} erase <device> (--start A --end B | --addr A --len N) --yes\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (alternative to --index)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --start 0xXXXX         Start address (with --end)");
                    Console.WriteLine("  --end 0xXXXX           End address (inclusive, with --start)");
                    Console.WriteLine("  --addr 0xXXXX          Start address (with --len)");
                    Console.WriteLine("  --len N                Length in bytes (with --addr)");
                    Console.WriteLine("  --yes                  Required confirmation flag");
                    break;


                case Commands.EraseAll:
                    Console.WriteLine($"{appName} erase-all - Erase entire flash\n");
                    Console.WriteLine($"Usage: {appName} erase-all <device> --yes [--no-mass-erase]\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (alternative to --index)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --yes                  Required confirmation flag");
                    Console.WriteLine("  --mass-erase           Use mass erase command (default: true)");
                    Console.WriteLine("  --no-mass-erase        Disable mass erase and fall back to block erase");
                    break;


                case Commands.Update:
                    Console.WriteLine($"{appName} update - Update firmware (erase + write + optional verify)\n");
                    Console.WriteLine($"Usage: {appName} update <device> --in fw.bin [options]\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (alternative to --index)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --in <file>            Firmware image file");
                    Console.WriteLine("  --addr 0xXXXX          Start address (default: from layout)");
                    Console.WriteLine("  --erase-all            Erase entire flash before writing");
                    Console.WriteLine("  --no-verify            Skip read-back verification");
                    Console.WriteLine("  --mass-erase           Prefer mass erase when erasing full device (default: true)");
                    Console.WriteLine("  --no-mass-erase        Disable mass erase and fall back to block erase");
                    break;


                case Commands.Reset:
                    Console.WriteLine($"{appName} reset - Exit DFU mode and jump to application\n");
                    Console.WriteLine($"Usage: {appName} reset <device> [--addr 0xXXXXXXXX]\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (alternative to --index)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --addr 0xXXXXXXXX      Jump to this address (optional)");
                    break;


                case Commands.Regions:
                    Console.WriteLine($"{appName} regions - List DFUse memory region names\n");
                    Console.WriteLine($"Usage: {appName} regions <device> [options]\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (alternative to --index)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --unique               Deduplicate region names (case-insensitive)");
                    Console.WriteLine("  --json                 Output JSON");
                    break;


                case Commands.Layout:
                    Console.WriteLine($"{appName} layout - Show DFUse memory layout(s)\n");
                    Console.WriteLine($"Usage: {appName} layout <device> [--region \"Internal Flash\"] [--blocks]\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (alternative to --index)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --region <name>        Show only the first region matching <name>");
                    Console.WriteLine("  --all-layouts          Show all layouts (default if --region not provided)");
                    Console.WriteLine("  --blocks               Include per-block ranges and permissions");
                    Console.WriteLine("  --details              Alias for --blocks");
                    Console.WriteLine("  --json                 Output JSON");
                    break;


                case Commands.Unlock:
                case Commands.RemoveReadProtection:
                    Console.WriteLine($"{appName} unlock - Remove read-out protection (mass erase + reset)\n");
                    Console.WriteLine($"Usage: {appName} unlock <device> --yes [--mass-erase-timeout-s N]\n");
                    Console.WriteLine("Device selection:");
                    Console.WriteLine("  --index N              Device index from 'list' command");
                    Console.WriteLine("  --path <path>          Device path (alternative to --index)");
                    Console.WriteLine("  --serial <serial>      Exact serial number match");
                    Console.WriteLine("  --name-contains <text> Match display/product name (requires --probe)");
                    Console.WriteLine("  --only                 Require exactly one matching device");
                    Console.WriteLine("  --first                Use the first matching device");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --backend <name>       Force backend when using --path (auto|winusb|sttub30|libusb)");
                    Console.WriteLine("  --yes                  Required confirmation flag");
                    Console.WriteLine("  --mass-erase-timeout-s N  Mass erase timeout override (seconds)");
                    Console.WriteLine("  --mass-erase-timeout-ms N Mass erase timeout override (milliseconds)");
                    break;


                case Commands.Watch:
                    Console.WriteLine($"{appName} watch - Watch for device arrival/removal events\n");
                    Console.WriteLine($"Usage: {appName} watch [options]\n");
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --interval-ms N        Poll interval in milliseconds (default: 1000)");
                    Console.WriteLine("  --probe-on-arrival     Probe device info on arrival (default: true)");
                    Console.WriteLine("  --vid 0x0483           Filter by vendor ID");
                    Console.WriteLine("  --pid 0xdf11           Filter by product ID");
                    Console.WriteLine("  --no-filter            Disable VID/PID filtering");
                    Console.WriteLine("  --backends <mask>      Backend mask: auto|all|winusb|sttub30|libusb (comma/| separated)");
                    break;

                default:
                    Console.WriteLine("No detailed help available for: " + command);
                    Console.WriteLine();
                    PrintHelp();
                    break;
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine($"{appName} - STM32 USB DFU utility (Linux/Windows)\n");
            Console.WriteLine("Usage:");
            Console.WriteLine($"  {appName} [global options] <command> [command options]");
            Console.WriteLine($"  {appName} <command> --help                Show command-specific help");
            Console.WriteLine($"  {appName} --help                         Show this help\n");

            Console.WriteLine("Commands:");
            Console.WriteLine("  list                           List DFU devices");
            Console.WriteLine("  info    <device>               Show device info (opens device)");
            Console.WriteLine("  read    <device> --addr A --len N --out file.bin");
            Console.WriteLine("  write   <device> --addr A --in  file.bin");
            Console.WriteLine("  erase   <device> (--start A --end B | --addr A --len N) --yes");
            Console.WriteLine("  erase-all <device> --yes [--no-mass-erase]");
            Console.WriteLine("  update  <device> --in fw.bin [--addr A] [--erase-all] [--no-verify]");
            Console.WriteLine("  reset   <device> Exit DFU mode and jump to app [--addr 0xXXXXXXXX]");
            Console.WriteLine("  regions <device>               List DFUse memory region names");
            Console.WriteLine("  layout  <device>               Show DFUse memory layout(s)");
            Console.WriteLine("  unlock  <device>               Remove read-out protection (mass erase + reset)");
            Console.WriteLine("  watch   [--interval-ms 1000] [--probe-on-arrival] [--vid ...] [--pid ...]\n");

            Console.WriteLine("Device selection (<device>):");
            Console.WriteLine("  --path <devicePath>            Select device by platform path");
            Console.WriteLine("  --index N                      Select device by index from 'list' output");
            Console.WriteLine("  --serial <serial>              Select device by exact serial number");
            Console.WriteLine("  --name-contains <text>         Match display/product name (requires --probe)");
            Console.WriteLine("  --only                         Require exactly one matching device (fails otherwise)");
            Console.WriteLine("  --first                        Use the first matching device (index 0)\n");

            Console.WriteLine("Global options:");
            Console.WriteLine("  --vid 0x0483                    Filter by vendor ID (default: 0x0483)");
            Console.WriteLine("  --pid 0xdf11                    Filter by product ID (default: 0xDF11)");
            Console.WriteLine("  --no-filter | --all             Disable VID/PID filtering (enumerate all DFU-capable devices)");
            Console.WriteLine("  --backends <mask>               Backend mask for discovery: auto|all|winusb|sttub30|libusb");
            Console.WriteLine("  --backend <name>                Force backend when using --path: auto|winusb|sttub30|libusb");
            Console.WriteLine("  --probe true|false              Probe product/serial strings during discovery (default: true)");
            Console.WriteLine("  --no-probe                      Disable probing product/serial strings");
            Console.WriteLine("  --json                          Output JSON for supported commands (list/info/regions/layout)");
            Console.WriteLine("  --quiet                         Reduce progress output");
            Console.WriteLine("  --version                       Show version information\n");

            Console.WriteLine("Examples:");
            Console.WriteLine($"  {appName} list");
            Console.WriteLine($"  {appName} --vid 0x0483 --pid 0xdf11 list");
            Console.WriteLine($"  {appName} list --json");
            Console.WriteLine($"  {appName} info --index 0");
            Console.WriteLine($"  {appName} info --serial 123456789ABC");
            Console.WriteLine($"  {appName} regions --only");
            Console.WriteLine($"  {appName} layout --index 0 --region \"Internal Flash\" --blocks");
            Console.WriteLine($"  {appName} read --index 0 --addr 0x08000000 --len 1024 --out dump.bin");
            Console.WriteLine($"  {appName} update --index 0 --in firmware.bin --erase-all");
        }

        #endregion
    }
}
