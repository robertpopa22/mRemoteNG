using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.Runtime.Versioning;
using System.Windows.Forms;
using System.Windows.Forms.Design;
using mRemoteNG.Resources.Language;

namespace mRemoteNG.UI.Controls.ConnectionInfoPropertyGrid
{
    [SupportedOSPlatform("windows")]
    public class PrivateKeyFileEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext? context)
        {
            return UITypeEditorEditStyle.Modal;
        }

        public override object? EditValue(ITypeDescriptorContext? context, IServiceProvider provider, object? value)
        {
            if (provider?.GetService(typeof(IWindowsFormsEditorService)) is not IWindowsFormsEditorService)
                return value;

            using var dialog = new OpenFileDialog
            {
                Title = Language.SelectPrivateKeyFile,
                Filter = $"{Language.FilterPuttyPrivateKeyFiles}|*.ppk|{Language.FilterAll}|*.*",
                CheckFileExists = true
            };

            string currentPath = value as string ?? string.Empty;
            if (!string.IsNullOrEmpty(currentPath))
                dialog.FileName = currentPath;

            return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : value;
        }
    }
}
