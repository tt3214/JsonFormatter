using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using JsonFormatter.Core;

namespace JsonFormatter.Tests
{
    // Pure logic only: no clipboard, no files, no windows.
    internal static class Program
    {
        private static int _passed;
        private static readonly List<string> Failures = new List<string>();

        private static ParseResult P(string json, bool lenient = false) => JsonParser.Parse(json, lenient);
        private static void Valid(string json, bool lenient = false)
        {
            var r = P(json, lenient);
            Assert(r.Ok, "should be valid: " + Show(json) + " -> " + (r.Error?.Summary ?? ""));
        }
        private static JsonError Invalid(string json, bool lenient = false)
        {
            var r = P(json, lenient);
            Assert(!r.Ok, "should be invalid: " + Show(json));
            Assert(r.Error.Line >= 1 && r.Error.Column >= 1 && !string.IsNullOrEmpty(r.Error.Message), "error has position and message");
            return r.Error;
        }
        private static string Show(string s) => s == null ? "null" : s.Length > 60 ? s.Substring(0, 60) + "..." : s.Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");

        private static string Min(string json, bool sort = false, bool esc = false, bool lenient = false)
        {
            var r = JsonTools.Run(json, new JsonOptions { Action = JsonAction.Minify, SortKeys = sort, EscapeNonAscii = esc, Lenient = lenient });
            Assert(r.Ok, "minify failed: " + (r.Error?.Summary ?? "") + " for " + Show(json));
            return r.Output;
        }
        private static string Fmt(string json, IndentStyle style = IndentStyle.TwoSpaces, bool sort = false, bool esc = false, bool lenient = false)
        {
            var r = JsonTools.Run(json, new JsonOptions { Action = JsonAction.Format, Indent = style, SortKeys = sort, EscapeNonAscii = esc, Lenient = lenient });
            Assert(r.Ok, "format failed: " + (r.Error?.Summary ?? "") + " for " + Show(json));
            return r.Output;
        }
        private static string Nest(int depth, string open, string close, string inner = "") =>
            string.Concat(Enumerable.Repeat(open, depth)) + inner + string.Concat(Enumerable.Repeat(close, depth));

        private static int Main()
        {
            // ---------- valid documents (RFC 8259) ----------
            Run("Valid: every kind of top-level value", () =>
            {
                foreach (var j in new[] { "{}", "[]", "\"\"", "\"abc\"", "0", "-0", "1", "-1", "1.5", "-0.5", "1E+2", "1e-2", "1.5e10", "true", "false", "null", " null ", "\t\r\n[ ]\n" })
                    Valid(j);
            });
            Run("Valid: nesting and whitespace", () =>
            {
                foreach (var j in new[] { "[[],[[]],{}]", "{\"a\":{\"b\":[]}}", "{\"\":1}", "[1 ,2\t,\r\n3]", " { \"a\" : [ 1 , 2 ] , \"b\" : null } ", "[true,false,null]", "{\"a\":{\"a\":{\"a\":{}}}}" })
                    Valid(j);
            });
            Run("Valid: string escapes", () =>
            {
                foreach (var j in new[] { "\"\\\"\\\\\\/\\b\\f\\n\\r\\t\"", "\"\\u0000\"", "\"\\u00e9\\u00E9\"", "\"\\ud83d\\ude00\"", "\"\\uD83D\\uDE00\"", "\"tab\\there\"", "\"del\u007f\"", "\"caf\u00e9 \u4e2d\u6587 \ud83d\ude00\"" })
                    Valid(j);
            });
            Run("Valid: a UTF-8 byte order mark at the start is ignored", () => { Valid("\uFEFF{\"a\":1}"); Assert(Min("\uFEFF[1, 2]") == "[1,2]"); });
            Run("Valid: numbers", () =>
            {
                foreach (var n in new[] { "0", "-0", "0.0", "-0.0", "0e0", "0E+0", "10", "123456789", "1.0", "0.000001", "1e5", "1E5", "1e+5", "1e-5", "-1.5e-10", "12345678901234567890123456789" })
                    Valid("[" + n + "]");
            });

            // ---------- invalid documents ----------
            Run("Invalid: empty or only whitespace", () =>
            {
                foreach (var j in new[] { "", "   ", "\n\t", null }) Assert(Invalid(j).Message.Contains("empty"), "message mentions empty");
            });
            Run("Invalid: structure", () =>
            {
                foreach (var j in new[] { "[", "{", "]", "}", "[1,]", "{\"a\":1,}", "[1 2]", "{\"a\" 1}", "{a:1}", "{'a':1}", "{\"a\":}", "{\"a\"}", "{\"a\":1 \"b\":2}", "[,1]", "[1,,2]", "{,}", "[1}", "{\"a\":1]", "{\"a\":1}}", "[] []", "{} x", "1 2", "[1,2", "{\"a\":[1,2}", "{\"a\"", "{\"a\":", ",", ":", "{\"a\":1,,\"b\":2}", "{1:2}", "{null:1}" })
                    Invalid(j);
            });
            Run("Invalid: numbers", () =>
            {
                foreach (var n in new[] { "01", "-01", "00", "1.", "-", "-.5", ".5", "+1", "1e", "1e+", "1E-", "0x10", "1.2.3", "--1", "1_000", "\u0661", "NaN", "Infinity", "-Infinity", "1f" })
                    Invalid("[" + n + "]");
            });
            Run("Invalid: words", () =>
            {
                foreach (var w in new[] { "True", "FALSE", "Null", "nul", "tru", "undefined", "nil", "None", "truee", "nulls" })
                    Invalid("[" + w + "]");
                Assert(Invalid("[True]").Message.Contains("lower case"), "case hint");
                Assert(Invalid("[NaN]").Message.Contains("not valid in JSON"), "NaN hint");
            });
            Run("Invalid: strings", () =>
            {
                foreach (var s in new[] { "\"abc", "\"a\nb\"", "\"a\rb\"", "\"a\tb\"", "\"\\x41\"", "\"\\u12\"", "\"\\uZZZZ\"", "\"\\u12G4\"", "\"\\", "\"\\'\"", "\"\\a\"", "'abc'", "\"\u0001\"", "\"\\ \"" })
                    Invalid(s);
                Assert(Invalid("\"a\u0000b\"").Message.Contains("control"), "NUL char");
            });
            Run("Invalid: odd whitespace and characters", () =>
            {
                foreach (var j in new[] { "\f1", "\u00a01", "[1\u00a0]", "\u200b1", "[1]\u0000", "@", "#", "[1;2]", "{\"a\":1;}", "\u2028[]", "<json>" })
                    Invalid(j);
                Invalid("[\uFEFF1]");
            });
            Run("Invalid: comments and trailing commas in strict mode", () =>
            {
                Assert(Invalid("// c\n1").Message.Contains("Comments"), "line comment hint");
                Assert(Invalid("/* c */ 1").Message.Contains("Comments"), "block comment hint");
                Assert(Invalid("[1] // c").Message.Contains("Comments"), "trailing comment");
                Assert(Invalid("[1,]").Message.Contains("Trailing commas"), "trailing comma hint");
                Assert(Invalid("{\"a\":1,}").Message.Contains("Trailing commas"), "trailing comma hint in object");
                Invalid("/");
                Invalid("[1 / 2]");
            });

            // ---------- lenient mode ----------
            Run("Lenient: comments and trailing commas are accepted and dropped", () =>
            {
                Assert(Min("// top\n{ /* a */ \"a\": 1, // one\n \"b\": [1, 2,], }\n/* end */", lenient: true) == "{\"a\":1,\"b\":[1,2]}");
                Assert(Min("[1,2,]", lenient: true) == "[1,2]");
                Assert(Min("{\"a\":1,}", lenient: true) == "{\"a\":1}");
                Assert(Min("[/* only a comment */]", lenient: true) == "[]");
                Assert(Min("\"a // not a comment\" // real", lenient: true) == "\"a // not a comment\"");
                Assert(Min("[\"/* x */\"]", lenient: true) == "[\"/* x */\"]");
            });
            Run("Lenient: real mistakes are still errors", () =>
            {
                foreach (var j in new[] { "[,]", "[1,,]", "{,}", "{\"a\":1,,}", "/* never closed", "[1 /* x ]", "{\"a\":}", "[1 2]", "{'a':1}", "[01]", "/", "[1] /x" })
                    Invalid(j, true);
                Assert(Invalid("/* open", true).Message.Contains("never closed"), "unclosed comment");
                Assert(Invalid("// only a comment", true).Message.Contains("empty"), "comment-only input is empty");
            });

            // ---------- error positions and excerpts ----------
            Run("Error position: line and column", () =>
            {
                var e = Invalid("{\n  \"a\": 1,\n  \"b\": ?\n}");
                Assert(e.Line == 3 && e.Column == 8, "line/col was " + e.Line + "," + e.Column);
                e = Invalid("[1,\n2,\n3,]");
                Assert(e.Line == 3 && e.Column == 3, "trailing comma " + e.Line + "," + e.Column);
                e = Invalid("x");
                Assert(e.Line == 1 && e.Column == 1, "first char");
                e = Invalid("[1");
                Assert(e.Line == 1 && e.Column == 3, "unexpected end");
                e = Invalid("[1,\n");
                Assert(e.Line == 2 && e.Column == 1, "end after newline");
            });
            Run("Error position: CRLF, lone CR and LF count as one line break each", () =>
            {
                var e = Invalid("[1,\r\n2,\r\n?]");
                Assert(e.Line == 3 && e.Column == 1, "crlf " + e.Line + "," + e.Column);
                e = Invalid("[1,\r2,\r?]");
                Assert(e.Line == 3 && e.Column == 1, "cr " + e.Line + "," + e.Column);
                e = Invalid("[1,\n\n\n?]");
                Assert(e.Line == 4, "blank lines");
            });
            Run("Error position: points at the problem (various)", () =>
            {
                Assert(Invalid("{\"a\":01}").Column == 7, "leading zero column");
                Assert(Invalid("{\"a\": tru}").Column == 7, "word start");
                Assert(Invalid("[\"abc]").Column == 2, "unclosed string reported at its opening quote");
                Assert(Invalid("[\"a\\qb\"]").Column == 4, "bad escape column");
                Assert(Invalid("{\"a\":1}}").Column == 8, "extra brace");
            });
            Run("Error excerpt and pointer", () =>
            {
                var e = Invalid("{\"name\": \"x\", \"age\": 12 \"city\": \"y\"}");
                Assert(e.Excerpt.Contains("\"city\""), "excerpt: " + e.Excerpt);
                Assert(e.Pointer.TrimEnd().EndsWith("^") && e.Pointer.IndexOf('^') == e.Column - 1, "pointer aligned for short line");
                Assert(e.Describe().Contains("Line 1, column 25"), "describe: " + e.Describe());
                var longLine = "[" + string.Join(",", Enumerable.Repeat("1234567890", 100)) + ",?]";
                e = Invalid(longLine);
                Assert(e.Excerpt.Length < 80 && e.Excerpt.StartsWith("\u2026"), "long line is cut: " + e.Excerpt.Length);
                Assert(e.Excerpt[e.Pointer.IndexOf('^')] == '?', "pointer under the bad character in a cut excerpt");
                e = Invalid("[1,\t?]");
                Assert(e.Excerpt.IndexOf('\t') < 0, "tabs replaced");
                e = Invalid("[1,\n2 3]");
                Assert(!e.Excerpt.Contains("\n") && e.Excerpt == "2 3]", "excerpt is one line: " + e.Excerpt);
            });

            // ---------- escapes, unicode ----------
            Run("Strings keep their exact spelling by default", () =>
            {
                var j = "[\"\\/\",\"\\u00E9\",\"\\ud83d\\ude00\",\"\u00e9\",\"\\u0041\"]";
                Assert(Min(j) == j, "escapes untouched: " + Min(j));
                Assert(Fmt("[\"\\/\"]") == "[\n  \"\\/\"\n]");
            });
            Run("Non-ASCII is kept as-is by default", () =>
            {
                var j = "{\"k\u00e9y\":\"\u4e2d\u6587 \ud83d\ude00\"}";
                Assert(Min(j) == j, "unchanged");
            });
            Run("Escape non-ASCII option", () =>
            {
                Assert(Min("[\"\u00e9\"]", esc: true) == "[\"\\u00e9\"]", Min("[\"\u00e9\"]", esc: true));
                Assert(Min("[\"\ud83d\ude00\"]", esc: true) == "[\"\\ud83d\\ude00\"]", "emoji becomes a surrogate pair of escapes");
                Assert(Min("{\"\u4e2d\":\"\u4e2d\"}", esc: true) == "{\"\\u4e2d\":\"\\u4e2d\"}", "keys too");
                Assert(Min("[\"a\\u00E9\",\"\\n\",\"\\\\\"]", esc: true) == "[\"a\\u00E9\",\"\\n\",\"\\\\\"]", "existing escapes untouched");
                Assert(Min("[\"x\u007fy\"]", esc: true) == "[\"x\u007fy\"]", "DEL is ASCII");
                Assert(Min("[\"\u00e9\"]", esc: false) == "[\"\u00e9\"]");
                var escaped = Min("[\"\u00e9\ud83d\ude00\"]", esc: true);
                Assert(JsonParser.DecodeString(escaped, JsonParser.Parse(escaped).Root.Children[0]) == "\u00e9\ud83d\ude00", "decodes back to the same text");
            });
            Run("Surrogate pairs are not warnings; lone surrogates are", () =>
            {
                Assert(P("[\"\\ud83d\\ude00\"]").Warnings.Count == 0, "valid pair");
                Assert(P("[\"\\uD83D\\uDE00\\uD83D\\uDE01\"]").Warnings.Count == 0, "two pairs");
                Assert(P("[\"\\ud83d\"]").Warnings.Count == 1, "lone high");
                Assert(P("[\"\\ude00\"]").Warnings.Count == 1, "lone low");
                Assert(P("[\"\\ud83dx\"]").Warnings.Count == 1, "high then text");
                Assert(P("[\"\\ud83d\\u0041\"]").Warnings.Count == 1, "high then non-low escape");
                Assert(P("[\"\\ude00\\ud83d\"]").Warnings[0].StartsWith("2 "), "reversed pair counts both");
                Assert(Min("[\"\\ud83d\"]") == "[\"\\ud83d\"]", "kept as written");
            });
            Run("DecodeString resolves escapes", () =>
            {
                var r = P("[\"a\\n\\t\\\"\\\\\\/\\u0041\\ud83d\\ude00\"]");
                Assert(JsonParser.DecodeString(r.Text, r.Root.Children[0]) == "a\n\t\"\\/A\ud83d\ude00");
            });

            // ---------- numbers ----------
            Run("Numbers keep their exact text", () =>
            {
                foreach (var n in new[] { "-0", "-0.0", "0e0", "1.0", "1.50", "1e2", "1E2", "1E+2", "1.5E-7", "100", "0.1", "12345678901234567890123456789", "-98765432109876543210", "3.141592653589793238462643383279", "0.1000000000000000055511151231257827", "1e400", "-1E400", "1e-400" })
                    Assert(Min("[" + n + "]") == "[" + n + "]", n + " changed to " + Min("[" + n + "]"));
            });
            Run("Numbers are never converted when formatting", () =>
            {
                var out1 = Fmt("{\"id\":12345678901234567890,\"x\":-0,\"y\":1.0,\"z\":1e400}");
                Assert(out1 == "{\n  \"id\": 12345678901234567890,\n  \"x\": -0,\n  \"y\": 1.0,\n  \"z\": 1e400\n}", out1);
            });
            Run("Numbers beyond a 64-bit float give a warning but are kept", () =>
            {
                var r = P("[1e400]");
                Assert(r.Ok && r.Warnings.Count == 1 && r.Warnings[0].Contains("too large"), "1e400");
                Assert(P("[-1E999,2e999]").Warnings[0].StartsWith("2 numbers"), "two counted");
                Assert(P("[1e308]").Warnings.Count == 0, "1e308 fits");
                Assert(P("[1.7976931348623157e308]").Warnings.Count == 0, "max double fits");
                Assert(P("[12345678901234567890]").Warnings.Count == 0, "big integers are fine (no float conversion)");
                Assert(P("[1e-400]").Warnings.Count == 0, "tiny is not a warning");
                Assert(P("[" + new string('9', 400) + "]").Warnings.Count == 1, "400-digit integer");
                Assert(Min("[" + new string('9', 400) + "]") == "[" + new string('9', 400) + "]", "400-digit integer kept");
            });

            // ---------- duplicate keys ----------
            Run("Duplicate keys are kept and reported", () =>
            {
                var r = P("{\"a\":1,\"a\":2}");
                Assert(r.Ok && r.DuplicateKeys == 1 && r.Warnings.Count == 1, "one duplicate");
                Assert(r.Warnings[0].Contains("\"a\"") && r.Warnings[0].Contains("line 1, column 8") && r.Warnings[0].Contains("column 2"), r.Warnings[0]);
                Assert(Min("{\"a\":1,\"a\":2}") == "{\"a\":1,\"a\":2}", "both kept");
                Assert(Fmt("{\"a\":1,\"a\":2}") == "{\n  \"a\": 1,\n  \"a\": 2\n}", "both kept when formatting");
            });
            Run("Duplicate keys: details", () =>
            {
                Assert(P("{\"a\":1,\"a\":2,\"a\":3}").DuplicateKeys == 2, "three uses = two duplicates");
                Assert(P("{\"a\":1,\"\\u0061\":2}").DuplicateKeys == 1, "an escaped spelling of the same key");
                Assert(P("{\"a\":{\"a\":1},\"b\":{\"a\":2}}").DuplicateKeys == 0, "same name at other levels is fine");
                Assert(P("[{\"a\":1},{\"a\":2}]").DuplicateKeys == 0, "different objects");
                Assert(P("{\"a\":1,\"A\":2}").DuplicateKeys == 0, "case differs");
                Assert(P("{\"a\":{\"x\":1,\"x\":2},\"a\":3}").DuplicateKeys == 2, "inner and outer");
                Assert(P("{\"\":1,\"\":2}").DuplicateKeys == 1, "empty key");
                Assert(P("{\"\\n\":1,\"\\u000a\":2}").DuplicateKeys == 1, "newline key");
                var many = "{" + string.Join(",", Enumerable.Range(0, 60).Select(i => "\"k\":" + i)) + "}";
                var r = P(many);
                Assert(r.DuplicateKeys == 59 && r.Warnings.Count == 21 && r.Warnings[20].Contains("39 more"), "warnings are capped: " + r.Warnings.Count + " / " + r.Warnings.Last());
            });
            Run("Duplicate keys survive sorting in their original order", () =>
            {
                Assert(Min("{\"b\":1,\"a\":2,\"a\":1}", sort: true) == "{\"a\":2,\"a\":1,\"b\":1}");
            });

            // ---------- depth ----------
            Run("Depth: 1000 levels are accepted (arrays, objects, mixed)", () =>
            {
                var arrays = Nest(1000, "[", "]");
                var r = P(arrays);
                Assert(r.Ok && r.Stats.MaxDepth == 1000 && r.Stats.Arrays == 1000, "1000 arrays");
                var objs = Nest(1000, "{\"a\":", "}", "1");
                r = P(objs);
                Assert(r.Ok && r.Stats.MaxDepth == 1000 && r.Stats.Objects == 1000, "1000 objects");
                var mixed = string.Concat(Enumerable.Range(0, 1000).Select(i => i % 2 == 0 ? "[" : "{\"k\":")) + "0" +
                            string.Concat(Enumerable.Range(0, 1000).Reverse().Select(i => i % 2 == 0 ? "]" : "}"));
                Assert(P(mixed).Ok, "mixed");
            });
            Run("Depth: 1001 levels are refused with a clear message", () =>
            {
                var e = Invalid(Nest(1001, "[", "]"));
                Assert(e.Message.Contains("1000") && e.Message.Contains("deeply"), e.Message);
                Assert(e.Line == 1 && e.Column == 1001, "points at the 1001st bracket: " + e.Column);
                Invalid(Nest(1001, "{\"a\":", "}", "1"));
            });
            Run("Depth: very deep input is refused quickly without crashing", () =>
            {
                var big = Nest(1000000, "[", "]");
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Invalid(big);
                Assert(sw.ElapsedMilliseconds < 3000, "took " + sw.ElapsedMilliseconds + " ms");
                Invalid(new string('[', 5000000));
            });
            Run("Depth: the limit can be changed by the caller", () =>
            {
                Assert(JsonParser.Parse("[[[]]]", false, 3).Ok);
                Assert(!JsonParser.Parse("[[[]]]", false, 2).Ok);
                Assert(JsonParser.Parse("1", false, 0).Ok, "scalars have depth 0");
            });
            Run("Depth: formatting and minifying at the limit work", () =>
            {
                var d = Nest(1000, "[", "]", "1");
                Assert(Min(d) == d, "minify");
                var f = Fmt(d);
                Assert(Min(f) == d, "format then minify");
                Assert(Fmt(d, IndentStyle.Tab, sort: true, esc: true).Length > 1000000, "deep tab indentation is large but fine");
                var o = Nest(1000, "{\"a\":", "}", "1");
                Assert(Min(Fmt(o, sort: true)) == o);
            });

            // ---------- format ----------
            const string Sample = "{\"b\":[1,2,{\"z\":null,\"y\":[]}],\"a\":{},\"c\":\"x\"}";
            Run("Format: 2 spaces", () =>
                Assert(Fmt(Sample) == "{\n  \"b\": [\n    1,\n    2,\n    {\n      \"z\": null,\n      \"y\": []\n    }\n  ],\n  \"a\": {},\n  \"c\": \"x\"\n}", Fmt(Sample)));
            Run("Format: 4 spaces", () =>
                Assert(Fmt("[1,{\"a\":[2]}]", IndentStyle.FourSpaces) == "[\n    1,\n    {\n        \"a\": [\n            2\n        ]\n    }\n]"));
            Run("Format: tab", () =>
                Assert(Fmt("[1,{\"a\":[2]}]", IndentStyle.Tab) == "[\n\t1,\n\t{\n\t\t\"a\": [\n\t\t\t2\n\t\t]\n\t}\n]"));
            Run("Format: scalars and empty containers", () =>
            {
                foreach (var j in new[] { "1", "\"x\"", "true", "null", "[]", "{}" }) Assert(Fmt(j) == j, j);
                Assert(Fmt("[[],{}]") == "[\n  [],\n  {}\n]");
                Assert(Fmt("  [ ]  ") == "[]");
            });
            Run("Format: strings with structural characters are not touched", () =>
            {
                var j = "{\"a,b\":\"{[}]:,\\\"\"}";
                Assert(Fmt(j) == "{\n  \"a,b\": \"{[}]:,\\\"\"\n}", Fmt(j));
                Assert(Min(Fmt(j)) == j);
            });
            Run("Format: output always uses \\n and has no trailing newline or spaces", () =>
            {
                var f = Fmt(Sample);
                Assert(f.IndexOf('\r') < 0 && !f.EndsWith("\n") && f.Split('\n').All(l => l == l.TrimEnd()), "clean output");
                Assert(Fmt("{\r\n\"a\":\r\n1}") == "{\n  \"a\": 1\n}");
            });

            // ---------- minify ----------
            Run("Minify removes whitespace outside strings only", () =>
            {
                Assert(Min(" {\n \"a b\" :  [ 1 ,\t2 ] ,\r\n \"c\" : \" x  y \" }\n") == "{\"a b\":[1,2],\"c\":\" x  y \"}");
                Assert(Min("[ ]") == "[]" && Min("{ }") == "{}");
            });

            // ---------- sorting ----------
            Run("Sort keys: recursive, arrays keep their order", () =>
            {
                Assert(Min("{\"b\":{\"d\":1,\"c\":2},\"a\":[{\"y\":1,\"x\":2},3,{\"n\":1,\"m\":2}]}", sort: true) ==
                       "{\"a\":[{\"x\":2,\"y\":1},3,{\"m\":2,\"n\":1}],\"b\":{\"c\":2,\"d\":1}}");
            });
            Run("Sort keys: ordinal order, by decoded name", () =>
            {
                Assert(Min("{\"a\":1,\"B\":2,\"_\":3,\"1\":4}", sort: true) == "{\"1\":4,\"B\":2,\"_\":3,\"a\":1}", "ordinal: digits, upper case, underscore, lower case");
                Assert(Min("{\"b\":1,\"\\u0061\":2,\"c\":3}", sort: true) == "{\"\\u0061\":2,\"b\":1,\"c\":3}", "escaped a sorts as a");
                Assert(Min("{\"\u00e9\":1,\"z\":2}", sort: true) == "{\"z\":2,\"\u00e9\":1}", "non-ASCII after ASCII");
                Assert(Min("{\"b\":1,\"\":2}", sort: true) == "{\"\":2,\"b\":1}", "empty key first");
            });
            Run("Sort keys: off by default keeps the original order", () =>
                Assert(Min("{\"b\":1,\"a\":2}") == "{\"b\":1,\"a\":2}"));
            Run("Sort keys: numbers and strings are copied exactly", () =>
                Assert(Min("{\"b\":1.50,\"a\":1E5}", sort: true) == "{\"a\":1E5,\"b\":1.50}"));
            Run("Sort keys is idempotent", () =>
            {
                var once = Fmt(Sample, sort: true);
                Assert(Fmt(once, sort: true) == once);
            });

            // ---------- round trips ----------
            Run("Round trip: format then minify equals the original minified", () =>
            {
                var docs = new[]
                {
                    Sample, "[]", "{}", "1", "-0", "\"x\"", "[1e400,12345678901234567890,-0.0,1E+2]", "{\"a\":{\"a\":{\"a\":[[[]]]}}}",
                    "[\"\\/\\u00e9\\ud83d\\ude00\u00e9\"]", "{\"k\":\"line\\nbreak\",\"t\\tab\":\"\\\"q\\\"\"}", SampleData.Order, "{\"a\":1,\"a\":2}",
                };
                foreach (var d in docs)
                {
                    var minified = Min(d);
                    foreach (var style in new[] { IndentStyle.TwoSpaces, IndentStyle.FourSpaces, IndentStyle.Tab })
                        Assert(Min(Fmt(d, style)) == minified, "round trip failed for " + Show(d) + " with " + style);
                    Assert(Fmt(Fmt(d)) == Fmt(d), "format is idempotent for " + Show(d));
                    Assert(Min(minified) == minified, "minify is idempotent for " + Show(d));
                    Assert(Min(Fmt(d, sort: true), sort: true) == Min(d, sort: true), "sorted round trip for " + Show(d));
                    Assert(Min(Fmt(d, esc: true)) == Min(d, esc: true), "escaped round trip for " + Show(d));
                }
            });
            Run("Round trip: random documents (seeded)", () =>
            {
                var rnd = new Random(12345);
                for (var i = 0; i < 300; i++)
                {
                    var sb = new StringBuilder();
                    Gen(rnd, sb, 0);
                    var d = sb.ToString();
                    var r1 = P(d);
                    Assert(r1.Ok, "generated doc must be valid: " + Show(d) + " -> " + r1.Error?.Summary);
                    var minified = Min(d);
                    var f = Fmt(d, (IndentStyle)(i % 3));
                    var r2 = P(f);
                    Assert(r2.Ok && r2.Stats.Objects == r1.Stats.Objects && r2.Stats.Arrays == r1.Stats.Arrays && r2.Stats.MaxDepth == r1.Stats.MaxDepth, "stats equal after format");
                    Assert(Min(f) == minified, "round trip for generated doc #" + i);
                    Assert(Min(d, sort: true).Length == minified.Length, "sorting keeps the length");
                }
            });
            Run("Fuzz: damaged documents never throw and always report a position", () =>
            {
                var rnd = new Random(777);
                var seeds = new[] { Sample, SampleData.Order, "[1.5e3,\"\\u00e9\",{\"a\":[true,false,null]}]" };
                var junk = "{}[]\",:\\/ \n\t0123456789-+.eEtrufalsn\u00e9\ud83d\x01";
                for (var i = 0; i < 4000; i++)
                {
                    var chars = seeds[i % seeds.Length].ToCharArray().ToList();
                    for (var k = rnd.Next(1, 4); k > 0; k--)
                    {
                        var pos = rnd.Next(chars.Count + 1);
                        switch (rnd.Next(3))
                        {
                            case 0: if (pos < chars.Count) chars.RemoveAt(pos); break;
                            case 1: chars.Insert(pos, junk[rnd.Next(junk.Length)]); break;
                            default: if (pos < chars.Count) chars[pos] = junk[rnd.Next(junk.Length)]; break;
                        }
                    }
                    var text = new string(chars.ToArray());
                    var r = P(text, i % 2 == 0);
                    if (r.Ok) Assert(JsonTools.Run(text, new JsonOptions { Action = JsonAction.Format, Lenient = i % 2 == 0 }).Output != null);
                    else Assert(r.Error.Offset >= 0 && r.Error.Offset <= text.Length && r.Error.Line >= 1 && r.Error.Excerpt != null && r.Error.Pointer.EndsWith("^"), "bad error info for " + Show(text));
                }
            });

            // ---------- stats and sizes ----------
            Run("Stats: objects, arrays and depth", () =>
            {
                var s = P("1").Stats; Assert(s.Objects == 0 && s.Arrays == 0 && s.MaxDepth == 0, "scalar");
                s = P("[]").Stats; Assert(s.Arrays == 1 && s.MaxDepth == 1, "empty array");
                s = P("{\"a\":[1,{\"b\":[[]]}],\"c\":{}}").Stats;
                Assert(s.Objects == 3 && s.Arrays == 3 && s.MaxDepth == 5, s.Objects + "/" + s.Arrays + "/" + s.MaxDepth);
                s = P("[[1],[2],[3]]").Stats; Assert(s.Arrays == 4 && s.MaxDepth == 2, "siblings do not add depth");
            });
            Run("Sizes are UTF-8 bytes before and after", () =>
            {
                var r = JsonTools.Run("[ \"\u00e9\" ]", new JsonOptions { Action = JsonAction.Minify });
                Assert(r.BytesBefore == 8 && r.BytesAfter == 6, r.BytesBefore + " -> " + r.BytesAfter);
                r = JsonTools.Run("[\"\ud83d\ude00\"]", new JsonOptions { Action = JsonAction.Minify, EscapeNonAscii = true });
                Assert(r.BytesBefore == 8 && r.BytesAfter == 16, r.BytesBefore + " -> " + r.BytesAfter);
                Assert(JsonTools.FormatSize(1) == "1 byte" && JsonTools.FormatSize(512) == "512 bytes");
                Assert(JsonTools.FormatSize(2048).EndsWith("KB") && JsonTools.FormatSize(5 * 1048576).EndsWith("MB"));
            });
            Run("Validate: success has no output, failure has an error", () =>
            {
                var ok = JsonTools.Run("{\"a\":1}", new JsonOptions { Action = JsonAction.Validate });
                Assert(ok.Ok && ok.Output == null && ok.Stats.Objects == 1 && ok.BytesAfter == 0);
                var bad = JsonTools.Run("{\"a\":1,}", new JsonOptions { Action = JsonAction.Validate });
                Assert(!bad.Ok && bad.Error != null && bad.Output == null);
                var lenient = JsonTools.Run("{\"a\":1,}", new JsonOptions { Action = JsonAction.Validate, Lenient = true });
                Assert(lenient.Ok);
            });
            Run("Failed format/minify give no output", () =>
            {
                var r = JsonTools.Run("[1,", new JsonOptions { Action = JsonAction.Format });
                Assert(!r.Ok && r.Output == null && r.Error.Message.Contains("array"));
                Assert(JsonTools.Run(null, new JsonOptions()).Ok == false);
            });
            Run("Warnings reach the result", () =>
            {
                var r = JsonTools.Run("{\"a\":1,\"a\":2,\"n\":1e999}", new JsonOptions { Action = JsonAction.Format });
                Assert(r.Ok && r.Warnings.Count == 2);
            });

            // ---------- performance smoke test ----------
            Run("Performance: a 4 MB array formats in a few seconds", () =>
            {
                var sb = new StringBuilder("[");
                for (var i = 0; i < 400000; i++) { if (i > 0) sb.Append(','); sb.Append("{\"id\":").Append(i).Append('}'); }
                sb.Append(']');
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var r = JsonTools.Run(sb.ToString(), new JsonOptions { Action = JsonAction.Format, SortKeys = true });
                Assert(r.Ok && r.Stats.Objects == 400000, "ok");
                Assert(sw.ElapsedMilliseconds < 10000, "took " + sw.ElapsedMilliseconds + " ms");
            });

            // ---------- sample data ----------
            Run("Sample data: the order is valid, the broken sample fails on the right line", () =>
            {
                var r = P(SampleData.Order);
                Assert(r.Ok && r.Warnings.Count == 0 && r.Stats.Objects == 4 && r.Stats.Arrays == 1);
                var e = Invalid(SampleData.Broken);
                Assert(e.Line == 4 && e.Message.Contains("Trailing commas"), e.Summary);
            });

            Console.WriteLine();
            Console.WriteLine(_passed + " passed, " + Failures.Count + " failed");
            foreach (var f in Failures) Console.WriteLine("  FAILED: " + f);
            return Failures.Count == 0 ? 0 : 1;
        }

        private static void Gen(Random rnd, StringBuilder sb, int depth)
        {
            var pick = depth > 4 ? rnd.Next(6) : rnd.Next(9);
            switch (pick)
            {
                case 0: sb.Append("null"); break;
                case 1: sb.Append(rnd.Next(2) == 0 ? "true" : "false"); break;
                case 2: sb.Append(new[] { "0", "-0", "1.50", "1E+2", "-12e-3", "123456789012345678901234567890", "1e400", "0.1" }[rnd.Next(8)]); break;
                case 3:
                case 4:
                case 5: sb.Append(RandomString(rnd)); break;
                case 6:
                case 7:
                    sb.Append('{');
                    var n = rnd.Next(0, 5);
                    for (var i = 0; i < n; i++)
                    {
                        if (i > 0) sb.Append(rnd.Next(2) == 0 ? "," : " ,\n");
                        sb.Append(RandomString(rnd)).Append(rnd.Next(2) == 0 ? ":" : " : ");
                        Gen(rnd, sb, depth + 1);
                    }
                    sb.Append('}');
                    break;
                default:
                    sb.Append('[');
                    var m = rnd.Next(0, 5);
                    for (var i = 0; i < m; i++)
                    {
                        if (i > 0) sb.Append(rnd.Next(2) == 0 ? "," : " , ");
                        Gen(rnd, sb, depth + 1);
                    }
                    sb.Append(']');
                    break;
            }
        }

        private static string RandomString(Random rnd)
        {
            var parts = new[] { "a", "key", "\\n", "\\\"", "\\\\", "\\/", "\\u00e9", "\u00e9", "\u4e2d", "\ud83d\ude00", "\\ud83d\\ude00", " ", "{", "]", ",", ":", "\\u0000", "12" };
            var sb = new StringBuilder("\"");
            for (var i = rnd.Next(0, 5); i > 0; i--) sb.Append(parts[rnd.Next(parts.Length)]);
            return sb.Append('"').ToString();
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("  ok   " + name);
            }
            catch (Exception ex)
            {
                Failures.Add(name + ": " + ex.Message);
                Console.WriteLine("  FAIL " + name + ": " + ex.Message);
            }
        }

        private static void Assert(bool condition, string message = "assertion failed")
        {
            if (!condition) throw new Exception(message);
        }
    }
}
