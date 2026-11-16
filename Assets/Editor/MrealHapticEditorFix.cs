// Put in Assets/Editor. Stop Play mode before using the menu.
// Applies a Windows Editor-only absolute DLL path to HapticPlugin.cs.
// Backs up the exact original outside Assets before Unity recompiles it.
#if UNITY_EDITOR_WIN
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Sample6Diagnostics
{
    internal static class MrealHapticEditorFix
    {
        private const string OriginalImport = "[DllImport(\"HapticsDirect\")]";
        private const string FixedImport = "[DllImport(MrealEditorHapticsLibrary)]";
        private const string Region = "#region DLL_Imports";
        private const int ExpectedImports = 27;

        [MenuItem("Tools/MREAL/Apply Editor DLL Path Fix")]
        private static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("MREAL Haptic Editor Fix", "Playを停止してから実行してください。", "OK");
                return;
            }

            string temporaryPath = null;
            try
            {
                if (IntPtr.Size != 8)
                    throw new InvalidOperationException("この修正は64-bit Windows Editor用です。");

                string scriptPath = Path.GetFullPath(Path.Combine(Application.dataPath,
                    "3DSystems/HapticsDirect/HapticScripts/HapticPlugin.cs"));
                string dllPath = Path.GetFullPath(Path.Combine(Application.dataPath,
                    "3DSystems/HapticsDirect/HapticPlugin/HapticsDirect.dll"));
                if (!File.Exists(scriptPath) || !File.Exists(dllPath))
                    throw new FileNotFoundException("HapticPlugin.csまたはHapticsDirect.dllが見つかりません。Sample6を開いてください。");

                string source = File.ReadAllText(scriptPath);
                if (source.Contains("MrealEditorHapticsLibrary"))
                {
                    EditorUtility.DisplayDialog("MREAL Haptic Editor Fix",
                        "修正用の定義が既にあります。追加の変更は行いません。", "OK");
                    return;
                }

                int count = Regex.Matches(source, Regex.Escape(OriginalImport)).Count;
                int regionCount = Regex.Matches(source, Regex.Escape(Region)).Count;
                if (count != ExpectedImports || regionCount != 1)
                    throw new InvalidOperationException("想定したソースと異なるため変更を中止しました。DLL参照="
                        + count + "（想定27）、DLL_Imports=" + regionCount + "（想定1）。");

                string newline = source.Contains("\r\n") ? "\r\n" : "\n";
                string declarations = string.Join(newline, new[]
                {
                    Region,
                    "#if UNITY_EDITOR_WIN",
                    "    // Local Editor workaround: reconfigure this path if the project moves.",
                    "    private const string MrealEditorHapticsLibrary = @\"" + dllPath.Replace("\"", "\"\"") + "\";",
                    "#else",
                    "    private const string MrealEditorHapticsLibrary = \"HapticsDirect\";",
                    "#endif"
                });
                string patched = source.Replace(OriginalImport, FixedImport).Replace(Region, declarations);

                // All files stay on the project's volume so File.Replace can save
                // the exact original as a backup while replacing the script.
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                string backupDirectory = Path.Combine(projectRoot, "MrealHapticBackups");
                Directory.CreateDirectory(backupDirectory);
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N");
                string backupPath = Path.Combine(backupDirectory, "HapticPlugin_" + stamp + ".cs.bak");
                temporaryPath = Path.Combine(backupDirectory, "HapticPlugin_" + stamp + ".tmp");
                File.WriteAllText(temporaryPath, patched, new UTF8Encoding(true));
                if (File.ReadAllText(scriptPath) != source)
                    throw new IOException("処理中に元ファイルが変更されました。変更を適用せずに中止します。");
                File.Replace(temporaryPath, scriptPath, backupPath);
                temporaryPath = null;

                Debug.Log("MREAL Haptic Editor Fix: updated " + count + " DLL imports.\nDLL: "
                    + dllPath + "\nBackup: " + backupPath);
                EditorUtility.DisplayDialog("MREAL Haptic Editor Fix",
                    "27か所のDLL参照を修正しました。\n\nバックアップ:\n" + backupPath
                    + "\n\nOKを押してコンパイル完了後、Unityを再起動してください。", "OK");
                AssetDatabase.Refresh();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("MREAL Haptic Editor Fix",
                    "修正を完了できませんでした。\n" + exception.Message, "OK");
            }
            finally
            {
                if (temporaryPath != null && File.Exists(temporaryPath))
                {
                    try { File.Delete(temporaryPath); }
                    catch (IOException exception) { Debug.LogWarning(exception.Message); }
                    catch (UnauthorizedAccessException exception) { Debug.LogWarning(exception.Message); }
                }
            }
        }
    }
}
#endif
