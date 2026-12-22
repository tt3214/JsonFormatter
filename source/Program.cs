using System;
using JsonFormatter.UI;
using WUH.Shared;

namespace JsonFormatter
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args) => UtilityForm.RunApp("JSON Formatter", () => new MainForm());
    }
}
