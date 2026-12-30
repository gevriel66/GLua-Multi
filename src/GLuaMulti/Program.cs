using GLuaMulti.Core;
using GLuaMulti.UI;

namespace GLuaMulti;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Elevated helper mode for admin-only OS actions (pagefile, standby sweep, page combining).
        if (args.Length > 0 && PagefileTools.IsHelperArg(args[0]))
        {
            var result = PagefileTools.RunHelperArg(args[0]);
            return result.Ok ? 0 : 1;
        }

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
            MessageBox.Show(e.Exception.Message, "GLua Multi - error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        Application.Run(new MainForm());
        return 0;
    }
}
