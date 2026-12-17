using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Каркас плагина (2026-12-17): один раз за запуск, в главном меню, пишет в KSP.log версию сборки и список патчей
    /// Harmony со своим идентификатором. Раньше здесь был BodyDump, который печатал числа тел для сравнения с Мохо;
    /// числа сняты и записаны в DEVELOPMENT.md §7, и класс удалён вместе с MapProbe.
    /// В главном меню, а не при старте: патчи ставятся в Instantly-аддонах, и к меню все уже стоят.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class PluginStartup : MonoBehaviour
    {
        public const string HarmonyId = "KerbIgni";

        private void Start()
        {
            Debug.Log("[KerbIgni] Плагин " + Assembly.GetExecutingAssembly().GetName().Version);
            int count = 0;
            foreach (MethodBase method in Harmony.GetAllPatchedMethods())
            {
                Patches info = Harmony.GetPatchInfo(method);
                if (info == null || !info.Owners.Contains(HarmonyId)) continue;
                count++;
                var line = new StringBuilder("[KerbIgni] Патч Harmony: ");
                line.Append(method.DeclaringType == null ? "" : method.DeclaringType.Name + ".").Append(method.Name);
                Append(line, "префиксы", info.Prefixes);
                Append(line, "постфиксы", info.Postfixes);
                Append(line, "преобразователи", info.Transpilers);
                Debug.Log(line.ToString());
            }
            Debug.Log("[KerbIgni] Патчей Harmony своего идентификатора: " + count);
            Destroy(gameObject);
        }

        // Все патчи метода, чужие тоже: видно, с кем наш делит метод.
        private static void Append(StringBuilder line, string kind, System.Collections.Generic.IList<Patch> list)
        {
            if (list == null || list.Count == 0) return;
            line.Append("; ").Append(kind).Append(':');
            foreach (Patch patch in list) line.Append(' ').Append(patch.owner);
        }
    }
}
