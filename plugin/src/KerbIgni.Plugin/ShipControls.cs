using System;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Кнопки звездолёта под отладкой (просьба автора 2026-12-23): телепорт и новое место. Обе сначала спрашивают: они
    /// портят историю тому, кто нажал из любопытства. Одни на оба мода: рисуют их окно Игни и вкладка «Игни» в настройках
    /// Kerb Navigator. Тот находит Draw и DialogOpen по именам, не переименовывать. Стили только из GUI.skin.
    /// Щелчок лишь записывает намерение, диалог открывает Update (его зовёт IgniWindow, он живёт всю игру).
    /// </summary>
    internal static class ShipControls
    {
        private static PopupDialog _dialog;
        private static string _title, _text;
        private static Action _action;

        /// <summary>Пока спрашиваем, окна прячутся: IMGUI рисуется поверх диалогов игры.</summary>
        internal static bool DialogOpen => _dialog != null;

        internal static void Draw()
        {
            // Одна под другой и одной ширины: в ряд подписи не помещаются уже по-русски.
            var teleport = new GUIContent(Loc.Story("Teleport"));
            var move = new GUIContent(Loc.Story("Move"));
            GUIStyle button = GUI.skin.button;
            float width = Mathf.Ceil(Mathf.Max(button.CalcSize(teleport).x, button.CalcSize(move).x));

            bool was = GUI.enabled, near = RuinsTeleport.Available;
            GUI.enabled = was && near;
            if (GUILayout.Button(teleport, GUILayout.Width(width))) Ask("Teleport", RuinsTeleport.Teleport);
            GUI.enabled = was && RuinsSite.Chosen;
            if (GUILayout.Button(move, GUILayout.Width(width))) Ask("Move", RuinsSite.Move);
            GUI.enabled = was;
            if (!near) GUILayout.Label(Loc.Story("TeleportNote"), GUI.skin.GetStyle(IgniSkin.NoteName));
        }

        private static void Ask(string key, Action action)
        {
            _title = Loc.Story(key);
            _text = Loc.Story(key + "Ask");
            _action = action;
        }

        internal static void Update()
        {
            if (_action == null) return;
            Action action = _action;
            _action = null;
            if (_dialog != null) return;
            var dialog = new MultiOptionDialog("KerbIgniShip", _text, _title, UISkinManager.defaultSkin,
                new DialogGUIButton(Loc.Story("Continue"), () => action()),
                new DialogGUIButton(Loc.Story("Cancel"), () => { }));
            _dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialog, false,
                UISkinManager.defaultSkin, true, string.Empty);
        }
    }
}
