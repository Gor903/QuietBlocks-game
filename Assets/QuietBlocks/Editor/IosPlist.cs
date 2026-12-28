#if UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace QuietBlocks.EditorTools
{
    public static class IosPlist
    {
        // Игра не шифрует ничего сверх системы; без ключа TestFlight держит каждую сборку на вопросе об экспорте
        const string EncryptionKey = "ITSAppUsesNonExemptEncryption";

        [PostProcessBuild]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;

            string plistPath = path + "/Info.plist";
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean(EncryptionKey, false);
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
