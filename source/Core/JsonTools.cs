using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace JsonFormatter.Core
{
    public enum JsonAction { Format, Minify, Validate }
    public enum IndentStyle { TwoSpaces, FourSpaces, Tab }

    public sealed class JsonOptions
    {
        public JsonAction Action = JsonAction.Format;
        public IndentStyle Indent = IndentStyle.TwoSpaces;
        public bool SortKeys;
        public bool EscapeNonAscii;
        /// <summary>Accept // and /* */ comments and trailing commas. Comments are not kept in the output.</summary>
        public bool Lenient;
    }

    public sealed class JsonResult
    {
        public bool Ok;
        /// <summary>The formatted or minified text. Null for Validate and for errors.</summary>
        public string Output;
        public JsonError Error;
        public List<string> Warnings = new List<string>();
        public JsonStats Stats = new JsonStats();
        public long BytesBefore;
        public long BytesAfter;
    }

    public static class JsonTools
    {
        public const long MaxFileBytes = 50L * 1024 * 1024;

        public static JsonResult Run(string text, JsonOptions options)
        {
            text = text ?? "";
            var doc = JsonParser.Parse(text, options.Lenient);
            var result = new JsonResult
            {
                Ok = doc.Ok,
                Error = doc.Error,
                Warnings = doc.Warnings,
                Stats = doc.Stats,
                BytesBefore = Encoding.UTF8.GetByteCount(text),
            };
            if (!doc.Ok || options.Action == JsonAction.Validate) return result;
            var w = new WriteOptions
            {
                Indent = options.Action == JsonAction.Minify ? null : IndentText(options.Indent),
                SortKeys = options.SortKeys,
                EscapeNonAscii = options.EscapeNonAscii,
            };
            result.Output = JsonWriter.Write(doc, w);
            result.BytesAfter = Encoding.UTF8.GetByteCount(result.Output);
            return result;
        }

        public static string IndentText(IndentStyle style) =>
            style == IndentStyle.Tab ? "\t" : style == IndentStyle.FourSpaces ? "    " : "  ";

        public static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + (bytes == 1 ? " byte" : " bytes");
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#", CultureInfo.CurrentCulture) + " KB";
            return (bytes / 1048576.0).ToString("0.#", CultureInfo.CurrentCulture) + " MB";
        }
    }
}
