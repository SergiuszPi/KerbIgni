using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Проба карты Игни (2026-12-15): первая выкладка показала, что подсолнечная точка и вулкан лежат не там, где
    /// их рисовала карта (долгота карты 0 не равна долготе игры 0). Пока планета не доведена, плагин один раз за
    /// заход в сферу влияния Игни пишет в KSP.log: когда и откуда светит Кербол, где у карты высота наибольшая
    /// (вулкан) и наименьшая, высоты вдоль экватора. По этим числам сдвигается SubLon в tools/MapGen.
    /// Убирается вместе с BodyDump на этапе 4.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class MapProbe : MonoBehaviour
    {
        private const string BodyName = "Igni";
        private bool _done;

        private IEnumerator Start()
        {
            while (true)
            {
                CelestialBody main = FlightGlobals.currentMainBody;
                if (!_done && main != null && main.bodyName == BodyName)
                {
                    _done = true;
                    yield return StartCoroutine(Probe(main));
                }
                else if (main != null && main.bodyName != BodyName)
                {
                    _done = false;
                }
                yield return new WaitForSeconds(2f);
            }
        }

        private static double NormLon(double lon)
        {
            lon %= 360.0;
            if (lon > 180.0) lon -= 360.0;
            if (lon < -180.0) lon += 360.0;
            return lon;
        }

        private IEnumerator Probe(CelestialBody body)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            yield return new WaitForSeconds(3f); // PQS успевает включиться

            Vector3d sunPos = Planetarium.fetch.Sun.position;
            double sunLat = body.GetLatitude(sunPos, false);
            double sunLon = NormLon(body.GetLongitude(sunPos, false));
            Debug.Log("[KerbIgni] Проба: UT " + Planetarium.GetUniversalTime().ToString("F0", c)
                + ", вращается " + body.rotates + ", синхронно " + body.tidallyLocked
                + ", период " + body.rotationPeriod.ToString("F1", c) + " с, начальный поворот "
                + body.initialRotation.ToString("F2", c) + ", угол сейчас " + body.rotationAngle.ToString("F2", c)
                + ". Кербол в зените: широта " + sunLat.ToString("F1", c) + ", долгота " + sunLon.ToString("F1", c));

            Vessel v = FlightGlobals.ActiveVessel;
            if (v != null && v.mainBody == body)
            {
                Debug.Log("[KerbIgni] Проба: аппарат на широте " + v.latitude.ToString("F2", c)
                    + ", долготе " + NormLon(v.longitude).ToString("F2", c)
                    + ", высота над океаном " + v.altitude.ToString("F0", c) + " м, над рельефом "
                    + v.heightFromTerrain.ToString("F0", c) + " м, биом " + (v.mainBody.BiomeMap != null
                        ? v.mainBody.BiomeMap.GetAtt(v.latitude * Mathf.Deg2Rad, v.longitude * Mathf.Deg2Rad).name
                        : "нет карты"));
            }

            // Экватор через 15 градусов
            var sb = new StringBuilder("[KerbIgni] Проба: высота рельефа на экваторе по долготе:");
            for (int lon = -180; lon < 180; lon += 15)
                sb.Append(' ').Append(lon).Append('=').Append(body.TerrainAltitude(0, lon, true).ToString("F0", c));
            Debug.Log(sb.ToString());

            // Биомы и высота в восьми точках проверки (игровые координаты, DEVELOPMENT.md §6): без посадки в каждую.
            if (body.BiomeMap != null)
            {
                double[,] pts = { { 0, -90 }, { 0, -135 }, { -1.7, -41 }, { -28.1, -127 }, { 0, -180 }, { 10, -180 }, { 37.1, 164 }, { 0, 90 } };
                string[] want = { "VolcanoCrater", "ScorchedPlain", "LavaSeas", "LavaSeas", "MountainBelt", "GreatRift", "TwilightValleys", "NightPlain" };
                var bs = new StringBuilder("[KerbIgni] Проба: биомы в точках проверки (широта, долгота: биом, ожидался, высота рельефа):");
                for (int i = 0; i < pts.GetLength(0); i++)
                {
                    double la = pts[i, 0], lo = pts[i, 1];
                    string name = body.BiomeMap.GetAtt(la * Mathf.Deg2Rad, lo * Mathf.Deg2Rad).name;
                    bs.Append("\n  ").Append(la.ToString("F1", c)).Append(", ").Append(lo.ToString("F1", c)).Append(": ").Append(name)
                      .Append(name == want[i] ? " (совпало)" : " (ожидался " + want[i] + ")")
                      .Append(", ").Append(body.TerrainAltitude(la, lo, true).ToString("F0", c)).Append(" м");
                }
                Debug.Log(bs.ToString());
            }

            // Сетка 3 градуса: наибольшая и наименьшая высота. По несколько строк за кадр, чтобы игра не замирала.
            double maxH = double.MinValue, minH = double.MaxValue, maxLat = 0, maxLon = 0, minLat = 0, minLon = 0;
            int below = 0, total = 0;
            for (int lat = -87; lat <= 87; lat += 3)
            {
                for (int lon = -180; lon < 180; lon += 3)
                {
                    double h = body.TerrainAltitude(lat, lon, true);
                    total++;
                    if (h < 0) below++;
                    if (h > maxH) { maxH = h; maxLat = lat; maxLon = lon; }
                    if (h < minH) { minH = h; minLat = lat; minLon = lon; }
                }
                if (lat % 12 == 0) yield return null;
            }
            Debug.Log("[KerbIgni] Проба: наибольшая высота " + maxH.ToString("F0", c) + " м на широте "
                + maxLat.ToString("F0", c) + ", долготе " + maxLon.ToString("F0", c)
                + "; наименьшая " + minH.ToString("F0", c) + " м на широте " + minLat.ToString("F0", c)
                + ", долготе " + minLon.ToString("F0", c) + "; ниже океана " + (100.0 * below / total).ToString("F1", c) + " %");
        }
    }
}
