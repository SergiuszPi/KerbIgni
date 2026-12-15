using System.Globalization;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Пишет в KSP.log числа нескольких тел один раз за запуск игры: сравнение для Игни (Мохо и Дюна
    /// как образцы, Кербин как точка отсчёта). 2026-12-15: числа науки стоковых тел лежат в префабе
    /// игры, а не в конфигах, и память о них неверна, поэтому их читают из запущенной игры.
    /// Запускается в главном меню: к этому моменту Kopernicus уже собрал систему тел.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class BodyDump : MonoBehaviour
    {
        // Игни в списке на случай, когда планета уже установлена: её числа тоже попадут в журнал.
        private static readonly string[] Names = { "Moho", "Duna", "Kerbin", "Igni" };

        private void Start()
        {
            foreach (string name in Names)
            {
                CelestialBody body = FlightGlobals.GetBodyByName(name);
                if (body == null)
                {
                    Debug.Log("[KerbIgni] Тело " + name + " не найдено");
                    continue;
                }
                Debug.Log(Describe(body));
            }
            Destroy(gameObject);
        }

        private static string Describe(CelestialBody body)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            CelestialBodyScienceParams s = body.scienceValues;
            var sb = new StringBuilder("[KerbIgni] Тело ");
            sb.Append(body.bodyName);
            sb.Append(": радиус ").Append(body.Radius.ToString("R", c));
            sb.Append(" м, тяжесть ").Append(body.GeeASL.ToString("R", c));
            sb.Append(" g, атмосфера ").Append(body.atmosphere);
            if (body.atmosphere)
            {
                sb.Append(" (давление ").Append(body.atmospherePressureSeaLevel.ToString("R", c));
                sb.Append(" кПа, высота ").Append(body.atmosphereDepth.ToString("R", c));
                sb.Append(" м, температура ").Append(body.atmosphereTemperatureSeaLevel.ToString("R", c));
                sb.Append(" К)");
            }
            sb.Append("; наука: посадка ").Append(s.LandedDataValue.ToString("R", c));
            sb.Append(", вода ").Append(s.SplashedDataValue.ToString("R", c));
            sb.Append(", полёт низко ").Append(s.FlyingLowDataValue.ToString("R", c));
            sb.Append(", полёт высоко ").Append(s.FlyingHighDataValue.ToString("R", c));
            sb.Append(", космос низко ").Append(s.InSpaceLowDataValue.ToString("R", c));
            sb.Append(", космос высоко ").Append(s.InSpaceHighDataValue.ToString("R", c));
            sb.Append(", возврат ").Append(s.RecoveryValue.ToString("R", c));
            sb.Append(", порог полёта ").Append(s.flyingAltitudeThreshold.ToString("R", c));
            sb.Append(" м, порог космоса ").Append(s.spaceAltitudeThreshold.ToString("R", c)).Append(" м");
            return sb.ToString();
        }
    }
}
