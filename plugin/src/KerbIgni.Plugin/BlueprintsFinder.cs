using System;
using KSP.Localization;
using KSP.UI.Screens;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Открытие «Чертежей» (решено автором 2026-12-17): только кербонавт на EVA у места развалин; аппарат чертежей не
    /// найдёт. Место - RuinsSite.Latitude и Longitude, радиус Radius метров по поверхности (высота не считается;
    /// корабль вместе с двигателями лежит внутри этого радиуса). Отметка в сохранении - состояние узла (блок Tech).
    /// Проверка раз в секунду, пока чертежи не найдены.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class BlueprintsFinder : MonoBehaviour
    {
        public const double Radius = 150;
        private const string BodyName = "Igni";
        private float _next;
        private bool _done;
        // Сколько секунд подряд кербонавт у развалин. 2026-12-22: после телепорта узел открылся в ту же секунду, до постройки
        // корабля, и надпись на экране автор не увидел. Теперь ждём корабль и пару секунд, а сообщение дублируется в почту.
        private int _near;
        private const int Settle = 3, NoShip = 20;

        private void Update()
        {
            if (_done || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                if (!RuinsSite.Chosen) { _done = true; return; }
                if (BlueprintsPatch.IsUnlocked()) { _done = true; return; }
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel == null || !vessel.isEVA || vessel.packed || vessel.mainBody == null || vessel.mainBody.bodyName != BodyName
                    || RuinsSite.SurfaceDistance(vessel.mainBody.Radius, vessel.latitude, vessel.longitude) > Radius)
                {
                    _near = 0;
                    return;
                }
                _near++;
                // Без корабля ждём дольше: если он не построится, чертежи всё равно должны найтись.
                if (_near < (GameObject.Find(RuinsShip.ObjectName) != null ? Settle : NoShip)) return;
                if (!BlueprintsPatch.Unlock()) return;
                _done = true;
                Debug.Log("[KerbIgni] Чертежи найдены: " + vessel.vesselName + " у развалин, узел " + BlueprintsPatch.BlueprintsId + " открыт");
                string text = Loc.Blueprints("Found", "Blueprints found in the wreck. The Blueprints node is open.");
                ScreenMessages.PostScreenMessage(text, 15f, ScreenMessageStyle.UPPER_CENTER);
                if (MessageSystem.Instance != null)
                    MessageSystem.Instance.AddMessage(new MessageSystem.Message(Loc.Blueprints("BlueprintsTitle", "Blueprints"),
                        text, MessageSystemButton.MessageButtonColor.GREEN, MessageSystemButton.ButtonIcons.ACHIEVE), true);
            }
            catch (Exception e)
            {
                _done = true;
                Debug.LogError("[KerbIgni] Поиск чертежей остановлен: " + e);
            }
        }
    }
}
