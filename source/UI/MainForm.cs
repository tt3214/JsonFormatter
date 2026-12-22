using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using JsonFormatter.Core;
using WUH.Shared;

namespace JsonFormatter.UI
{
    public sealed class MainForm : UtilityForm
    {
        private const string AppName = "JSON Formatter";
        // Windows text boxes get very slow with huge text, so big input or output is shown as a preview only.
        private const int PreviewChars = 1000000;

        private readonly StatusPanel _status;
        private readonly TextBox _input;
        private readonly TextBox _output;
        private readonly Label _inputLabel;
        private readonly Label _outputLabel;
        private readonly Label _stats;
        private readonly Label _warnings;
        private readonly ComboBox _indent;
        private readonly CheckBox _sort;
        private readonly CheckBox _escape;
        private readonly CheckBox _lenient;
        private readonly Button _format;
        private readonly Button _minify;
        private readonly Button _validate;
        private readonly Button _open;
        private readonly Button _paste;
        private readonly Button _clear;
        private readonly Button _save;
        private readonly Button _copy;

        private string _bigInput;   // full text when the input box only shows a preview
        private string _fullOutput; // full result (the output box may show only a preview)
        private bool _busy;
        private int _job;

        public MainForm() : base(AppName, "Format, minify, sort and check JSON. Everything stays on this PC.", 1000)
        {
            var sample = Environment.GetEnvironmentVariable("WUH_SAMPLE");

            _status = NewStatusPanel();
            _status.Visible = false;
            Root.Controls.Add(_status);

            _open = SecondaryButton("Open file\u2026", 110);
            _paste = SecondaryButton("Paste", 80);
            _clear = SecondaryButton("Clear", 80);
            _format = PrimaryButton("Format", 96);
            _minify = SecondaryButton("Minify", 88);
            _validate = SecondaryButton("Validate", 92);
            var top = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, S(8)) };
            foreach (var b in new[] { _open, _paste, _clear }) { b.Margin = new Padding(0, 0, S(8), 0); top.Controls.Add(b); }
            var gap = new Label { Width = S(130), Height = 1, Margin = Padding.Empty };
            top.Controls.Add(gap);
            foreach (var b in new[] { _format, _minify, _validate }) { b.Margin = new Padding(0, 0, S(8), 0); top.Controls.Add(b); }
            Root.Controls.Add(top);

            _indent = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = S(110),
                BackColor = Theme.InputBackground,
                ForeColor = Theme.Text,
                Margin = new Padding(0, S(2), S(14), 0),
                AccessibleName = "Indent",
            };
            _indent.Items.AddRange(new object[] { "2 spaces", "4 spaces", "Tab" });
            _indent.SelectedIndex = 0;
            _sort = Option("Sort keys");
            _escape = Option("Escape non-ASCII");
            _lenient = Option("Allow comments and trailing commas");
            var opts = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, S(8)) };
            var indentLabel = new Label { Text = "Indent", AutoSize = true, Margin = new Padding(0, S(6), S(6), 0), UseMnemonic = false };
            opts.Controls.Add(indentLabel);
            opts.Controls.Add(_indent);
            foreach (var c in new[] { _sort, _escape, _lenient }) { c.Margin = new Padding(0, S(3), S(14), 0); opts.Controls.Add(c); }
            Root.Controls.Add(opts);

            var boxWidth = (ContentWidth - S(12)) / 2;
            var boxHeight = S(300);
            _inputLabel = FieldLabel("Input");
            _outputLabel = FieldLabel("Output");
            _input = NewBox(boxWidth, boxHeight, false, "JSON input");
            _output = NewBox(boxWidth, boxHeight, true, "JSON output");
            var grid = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, AutoSize = true, Margin = new Padding(0, 0, 0, S(6)) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, boxWidth + S(12)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, boxWidth));
            _inputLabel.Margin = new Padding(0, 0, 0, S(2));
            _outputLabel.Margin = new Padding(0, 0, 0, S(2));
            _input.Margin = new Padding(0, 0, S(12), 0);
            _output.Margin = Padding.Empty;
            grid.Controls.Add(_inputLabel, 0, 0);
            grid.Controls.Add(_outputLabel, 1, 0);
            grid.Controls.Add(_input, 0, 1);
            grid.Controls.Add(_output, 1, 1);
            Root.Controls.Add(grid);

            _stats = new Label { AutoSize = true, MaximumSize = new Size(ContentWidth, 0), ForeColor = Theme.MutedText, Font = new Font("Segoe UI", 8.75f), Margin = new Padding(0, 0, 0, S(2)), UseMnemonic = false, Text = " " };
            _warnings = new Label { AutoSize = true, MaximumSize = new Size(ContentWidth, 0), ForeColor = Theme.Warning, Font = new Font("Segoe UI", 8.75f), Margin = new Padding(0, 0, 0, S(8)), UseMnemonic = false, Visible = false };
            Root.Controls.Add(_stats);
            Root.Controls.Add(_warnings);

            _save = SecondaryButton("Save output\u2026", 116);
            _copy = SecondaryButton("Copy output", 108);
            var close = SecondaryButton("Close");
            Root.Controls.Add(ButtonRow(close, _copy, _save));
            Root.Controls.Add(FooterLabel(
                "Version " + Version + "  \u00b7  Numbers and text are copied exactly as written (nothing is converted). Nothing is installed, saved or sent over the internet."));

            _format.Click += (s, e) => Run(JsonAction.Format);
            _minify.Click += (s, e) => Run(JsonAction.Minify);
            _validate.Click += (s, e) => Run(JsonAction.Validate);
            _open.Click += (s, e) => OpenFile();
            _paste.Click += (s, e) => PasteText();
            _clear.Click += (s, e) => ClearAll();
            _save.Click += (s, e) => SaveOutput();
            _copy.Click += (s, e) => CopyOutput();
            close.Click += (s, e) => Close();
            CancelButton = close;
            AcceptButton = _format;

            AllowDrop = true;
            foreach (var c in new Control[] { this, _input, _output })
            {
                c.AllowDrop = true;
                c.DragEnter += OnDragEnter;
                c.DragDrop += OnDragDrop;
            }
            _input.TextChanged += (s, e) => UpdateButtons();

            if (sample != null)
            {
                _input.Text = (sample == "error" ? SampleData.Broken : SampleData.Order).Replace("\n", "\r\n");
                Shown += (s, e) => Run(sample == "error" ? JsonAction.Validate : JsonAction.Format);
            }
            UpdateButtons();
        }

        private TextBox NewBox(int width, int height, bool readOnly, string name) => new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = !readOnly, // the input wraps long one-line JSON; the output keeps lines intact and scrolls
            AcceptsTab = !readOnly,
            ReadOnly = readOnly,
            MaxLength = int.MaxValue,
            Font = new Font("Consolas", 10f),
            Size = new Size(width, height),
            BackColor = Theme.InputBackground,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            AccessibleName = name,
        };

        private string InputText => _bigInput ?? _input.Text;

        private void UpdateButtons()
        {
            var hasInput = _bigInput != null || _input.TextLength > 0;
            var idle = !_busy;
            _format.Enabled = _minify.Enabled = _validate.Enabled = idle && hasInput;
            _open.Enabled = _paste.Enabled = idle;
            _clear.Enabled = idle && (hasInput || _fullOutput != null);
            _save.Enabled = _copy.Enabled = idle && _fullOutput != null;
        }

        private void ShowStatus(StatusKind kind, string message, string detail = null)
        {
            _status.Show(kind, message, detail);
            _status.Visible = true;
        }

        private JsonOptions CurrentOptions(JsonAction action) => new JsonOptions
        {
            Action = action,
            Indent = _indent.SelectedIndex == 2 ? IndentStyle.Tab : _indent.SelectedIndex == 1 ? IndentStyle.FourSpaces : IndentStyle.TwoSpaces,
            SortKeys = _sort.Checked,
            EscapeNonAscii = _escape.Checked,
            Lenient = _lenient.Checked,
        };

        /// <summary>Runs work on a thread with a big stack so the window stays responsive.</summary>
        private void RunBackground<T>(Func<T> work, Action<T> done, Action<Exception> failed)
        {
            _busy = true;
            UpdateButtons();
            UseWaitCursor = true;
            var job = ++_job;
            var thread = new Thread(() =>
            {
                T value = default(T);
                Exception error = null;
                try { value = work(); }
                catch (Exception ex) { error = ex; }
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (job != _job) return;
                        _busy = false;
                        UseWaitCursor = false;
                        if (error != null) failed(error); else done(value);
                        UpdateButtons();
                    }));
                }
                catch (InvalidOperationException) { }
            }, 64 * 1024 * 1024) { IsBackground = true };
            thread.Start();
        }

        private void Run(JsonAction action)
        {
            if (_busy) return;
            var text = InputText;
            var options = CurrentOptions(action);
            _stats.Text = "Working\u2026";
            RunBackground(() => JsonTools.Run(text, options), r => ShowResult(r, action, options), ex => Failed(ex));
        }

        private void Failed(Exception ex)
        {
            _stats.Text = " ";
            if (ex is OutOfMemoryException)
                ShowStatus(StatusKind.Error, "There is not enough memory for this much JSON.", "Try a smaller file, or close other programs and try again.");
            else
                ShowStatus(StatusKind.Error, "Something went wrong.", "Details: " + ex.GetType().Name);
        }

        private void ShowResult(JsonResult r, JsonAction action, JsonOptions options)
        {
            _warnings.Visible = r.Warnings.Count > 0;
            _warnings.Text = string.Join("\n", r.Warnings.Select(w => "\u26a0 " + w));
            if (!r.Ok)
            {
                SetOutput(null);
                _stats.Text = " ";
                ShowStatus(StatusKind.Error, "Line " + r.Error.Line + ", column " + r.Error.Column + ": " + r.Error.Message,
                    "Near:  " + MarkSpot(r.Error));
                GoToError(r.Error);
                return;
            }
            var counts = Plural(r.Stats.Objects, "object") + ", " + Plural(r.Stats.Arrays, "array") + ", depth " + r.Stats.MaxDepth;
            if (action == JsonAction.Validate)
            {
                _stats.Text = "Input " + JsonTools.FormatSize(r.BytesBefore) + "  \u00b7  " + counts;
                ShowStatus(StatusKind.Success, "This is valid JSON" + (options.Lenient ? " (comments and trailing commas allowed)." : "."),
                    r.Warnings.Count > 0 ? "It has warnings, shown below the boxes." : null);
                return;
            }
            SetOutput(r.Output);
            _stats.Text = "Size: " + JsonTools.FormatSize(r.BytesBefore) + " \u2192 " + JsonTools.FormatSize(r.BytesAfter) + "  \u00b7  " + counts;
            if (r.Warnings.Count > 0) ShowStatus(StatusKind.Warning, (action == JsonAction.Format ? "Formatted" : "Minified") + ", with warnings.", "See the warnings below the boxes.");
            else _status.Visible = false;
        }

        private static string MarkSpot(JsonError e)
        {
            var at = Math.Min(e.Excerpt.Length, e.Pointer.Length - 1);
            return e.Excerpt.Substring(0, at) + " \u00ab here \u00bb " + e.Excerpt.Substring(at);
        }

        private static string Plural(int n, string word) => n + " " + word + (n == 1 ? "" : "s");

        private void GoToError(JsonError e)
        {
            if (_bigInput != null) return;
            _input.Select(Math.Min(_input.TextLength, e.Offset), 0); // the parser read exactly the box text
            _input.ScrollToCaret();
        }

        private void SetOutput(string text)
        {
            _fullOutput = text;
            if (text == null) { _output.Text = ""; _outputLabel.Text = "Output"; return; }
            if (text.Length > PreviewChars)
            {
                _output.Text = text.Substring(0, PreviewChars).Replace("\n", "\r\n");
                _outputLabel.Text = "Output (preview of the first " + PreviewChars.ToString("N0") + " characters; Save and Copy use all of it)";
            }
            else
            {
                _output.Text = text.Replace("\n", "\r\n");
                _outputLabel.Text = "Output";
            }
        }

        private void SetInput(string text, string source)
        {
            if (text.Length > PreviewChars)
            {
                _bigInput = text;
                _input.ReadOnly = true;
                _input.Text = text.Substring(0, PreviewChars);
                _inputLabel.Text = "Input (" + source + ": preview of the first " + PreviewChars.ToString("N0") + " characters; Format uses all of it)";
            }
            else
            {
                _bigInput = null;
                _input.ReadOnly = false;
                _input.Text = text;
                _inputLabel.Text = source == null ? "Input" : "Input (" + source + ")";
            }
            SetOutput(null);
            _warnings.Visible = false;
            _stats.Text = " ";
            _status.Visible = false;
            UpdateButtons();
        }

        private void ClearAll()
        {
            SetInput("", null);
            _input.Focus();
        }

        private void PasteText()
        {
            string text;
            try { text = Clipboard.ContainsText() ? Clipboard.GetText() : null; }
            catch (ExternalException) { ShowStatus(StatusKind.Warning, "Windows would not let this program read the clipboard.", "Try again in a moment."); return; }
            if (string.IsNullOrEmpty(text)) { ShowStatus(StatusKind.Info, "The clipboard has no text."); return; }
            SetInput(text, "pasted");
        }

        private void CopyOutput()
        {
            if (_fullOutput == null) return;
            try
            {
                Clipboard.SetText(_fullOutput.Replace("\n", "\r\n"));
                ShowStatus(StatusKind.Success, "Output copied.", "Size: " + JsonTools.FormatSize(Encoding.UTF8.GetByteCount(_fullOutput)));
            }
            catch (ExternalException) { ShowStatus(StatusKind.Warning, "Windows would not let this program use the clipboard.", "Try again in a moment, or use Save output."); }
        }

        private void SaveOutput()
        {
            if (_fullOutput == null) return;
            using (var dlg = new SaveFileDialog { Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*", FileName = "output.json", DefaultExt = "json", OverwritePrompt = true })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dlg.FileName, _fullOutput, new UTF8Encoding(false));
                    ShowStatus(StatusKind.Success, "Saved.", Path.GetFileName(dlg.FileName) + " (" + JsonTools.FormatSize(new FileInfo(dlg.FileName).Length) + ", UTF-8, no byte order mark)");
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ShowStatus(StatusKind.Error, "The file could not be saved.", ex is UnauthorizedAccessException ? "Windows did not allow writing there. Choose another folder." : "The disk may be full or the file is open in another program.");
                }
            }
        }

        private void OpenFile()
        {
            using (var dlg = new OpenFileDialog { Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*", Title = "Open JSON file" })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadFile(dlg.FileName);
            }
        }

        private void LoadFile(string path)
        {
            if (_busy) return;
            long length;
            try { length = new FileInfo(path).Length; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                ShowStatus(StatusKind.Error, "That file could not be opened.", "Check that it still exists."); return;
            }
            if (length > JsonTools.MaxFileBytes)
            {
                ShowStatus(StatusKind.Warning, "That file is too large (" + JsonTools.FormatSize(length) + ").",
                    "JSON Formatter opens files up to " + JsonTools.FormatSize(JsonTools.MaxFileBytes) + ". Split the file, or use a command-line tool for files this big.");
                return;
            }
            _stats.Text = "Reading the file\u2026";
            RunBackground(() => File.ReadAllText(path, new UTF8Encoding(false)), // also understands UTF-8 and UTF-16 byte order marks
                text => SetInput(text, Path.GetFileName(path)),
                ex =>
                {
                    _stats.Text = " ";
                    ShowStatus(StatusKind.Error, "That file could not be read.",
                        ex is UnauthorizedAccessException ? "Windows did not allow reading it." : ex is OutOfMemoryException ? "There is not enough memory for a file this big." : "It may be open in another program or no longer exist.");
                });
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = !_busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            if (_busy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            if (files.Length > 1) ShowStatus(StatusKind.Info, "Only the first file was opened.");
            LoadFile(files[0]);
        }
    }
}
