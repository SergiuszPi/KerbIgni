using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Копия делается при запуске игры (<see cref="Make"/>), а сказать о ней можно только в главном меню: окно одно, с
    /// именами игр и порядком возврата. Без порядка игрок загрузил бы копию с установленной Игни и решил, что она не помогла.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class BackupNotice : MonoBehaviour
    {
        private static List<string> _copied;

        /// <summary>
        /// Только до первой записи модом своих файлов: feedback.txt пишется на каждом запуске, и по нему видно, что Игни
        /// уже запускали (игроки 0.8.0 при обновлении копию не получают, она была бы не «до»).
        /// </summary>
        internal static void Make()
        {
            if (File.Exists(TunedFile.Path(RatingPrompt.StateFile))) return;
            try
            {
                _copied = SaveBackup.Make(KSPUtil.ApplicationRootPath + "saves",
                    error => Debug.LogWarning("[KerbIgni] Копия сохранения не сделана, " + error));
                Debug.Log("[KerbIgni] Первый запуск, копии " + SaveBackup.CopyName + ": " + _copied.Count);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[KerbIgni] Копии сохранений не сделаны: " + e.Message);
            }
        }

        private void Start()
        {
            if (_copied != null && _copied.Count > 0)
                PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new MultiOptionDialog("KerbIgniBackup",
                        Loc.Story("BackupText", string.Join(", ", _copied.ToArray())),
                        Loc.Story("BackupTitle"),
                        UISkinManager.defaultSkin,
                        new DialogGUIButton(Loc.Story("BackupOk"), delegate { })),
                    false, UISkinManager.defaultSkin, true, string.Empty);
            Destroy(gameObject);
        }
    }
}
