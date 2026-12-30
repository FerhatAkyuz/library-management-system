using DevExpress.XtraEditors;

namespace ATLAS.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        System.Windows.Forms.Application.Run(new XtraForm { Text = "ATLAS - Advanced Library Management System", Width = 900, Height = 600 });
    }
}
