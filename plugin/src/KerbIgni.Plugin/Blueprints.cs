using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.UI.Screens;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Узлы технологий звездолёта (этап 6, DEVELOPMENT.md §10): «Чертежи» с ценой 0, который открывает только кербонавт у
    /// развалин (BlueprintsFinder), и три узла за науку: двигатель и топливо зависят от него, конвертер - от топлива. Дерево не подменяется файлом TechTree.cfg:
    /// это сломало бы чужие моды, правящие дерево, поэтому узлы добавляет постфикс Harmony на RDTechTree.GetTechNodesFromDB.
    /// Второй постфикс, на ResearchAndDevelopment.OnLoad, кладёт запись узлов в состоянии Unavailable в старых сохранениях:
    /// у них нет блока Tech для нового узла, и RDTech.Start падает с NullReferenceException на GetTechState(id).state (§7).
    /// Оба постфикса не возвращают ничего и не трогают чужое: ошибка пишется в журнал, игра идёт дальше без нашего узла.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class BlueprintsPatch : MonoBehaviour
    {
        public const string BlueprintsId = "kerbIgniBlueprints", DriveId = "kerbIgniDrive", FuelId = "kerbIgniFuel",
            ConverterId = "kerbIgniConverter";

        private struct Node
        {
            public string Id, Name, Icon, Parent, Pos;
            public int Cost;
        }

        // Значки свои (tools/MapGen/NodeIcons.cs): имя с «/» игра читает как путь к картинке в GameData.
        // Позиции правее самых дальних узлов стокового дерева (у них x = -952, высоты 711-1470).
        private static readonly Node[] Nodes =
        {
            new Node { Id = BlueprintsId, Name = "Blueprints", Icon = "KerbIgni/Icons/nodeBlueprints", Parent = null, Pos = "-700,1000,0", Cost = 0 },
            new Node { Id = DriveId, Name = "Drive", Icon = "KerbIgni/Icons/nodeDrive", Parent = BlueprintsId, Pos = "-480,1100,0", Cost = 2000 },
            new Node { Id = FuelId, Name = "Fuel", Icon = "KerbIgni/Icons/nodeFuel", Parent = BlueprintsId, Pos = "-480,900,0", Cost = 1000 },
            // Свой узел у конвертера - по слову автора 2026-12-22; был в узле топлива вместе с баками.
            new Node { Id = ConverterId, Name = "Plant", Icon = "KerbIgni/Icons/nodeConverter", Parent = FuelId, Pos = "-260,900,0", Cost = 1500 },
        };

        private void Awake()
        {
            // Аддон один на всю игру: доклад принимают и в полёте, и при возвращении аппарата.
            DontDestroyOnLoad(this);
            GameEvents.OnScienceRecieved.Add(Received);

            try
            {
                var harmony = new Harmony(PluginStartup.HarmonyId);
                MethodInfoHolder.Patch(harmony);
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Патчи узла Чертежи не поставлены: " + e);
            }
        }

        private static class MethodInfoHolder
        {
            public static void Patch(Harmony harmony)
            {
                var tree = AccessTools.Method(typeof(RDTechTree), "GetTechNodesFromDB");
                if (tree == null) Debug.LogError("[KerbIgni] Нет метода RDTechTree.GetTechNodesFromDB: узла Чертежи не будет");
                else harmony.Patch(tree, postfix: new HarmonyMethod(typeof(BlueprintsPatch), nameof(TreePostfix)));

                var load = AccessTools.Method(typeof(ResearchAndDevelopment), "OnLoad");
                if (load == null) Debug.LogError("[KerbIgni] Нет метода ResearchAndDevelopment.OnLoad: старые сохранения не защищены");
                else harmony.Patch(load, postfix: new HarmonyMethod(typeof(BlueprintsPatch), nameof(LoadPostfix)));
            }
        }

        // Постфикс на RDTechTree.GetTechNodesFromDB(ref ConfigNode treeNode): добавляет RDNode прямо в treeNode. Было
        // (до 2026-12-22): искался вложенный узел «TechTree», а игра копирует его содержимое в сам treeNode, и постфикс молча
        // выходил: после доклада о чертежах узлов в дереве не было (замечено автором).
        private static void TreePostfix(ref ConfigNode treeNode)
        {
            try
            {
                // Пока чертежи не доложены, узлов звездолёта в дереве нет (решено автором 2026-12-22).
                if (!IsUnlocked()) return;
                ConfigNode tree = treeNode;
                // Пустой - в базе дерева нет, игра прочтёт файл и этот узел выбросит.
                if (tree == null || !tree.HasNode("RDNode")) return;
                var have = new HashSet<string>();
                foreach (ConfigNode n in tree.GetNodes("RDNode")) have.Add(n.GetValue("id"));
                foreach (Node node in Nodes)
                {
                    // Узел с таким id уже есть (повторная загрузка дерева или чужая запись): не трогаем.
                    if (have.Contains(node.Id)) continue;
                    ConfigNode rd = tree.AddNode("RDNode");
                    rd.AddValue("id", node.Id);
                    rd.AddValue("title", "#LOC_KerbIgni_Blueprints_" + node.Name + "Title");
                    rd.AddValue("description", "#LOC_KerbIgni_Blueprints_" + node.Name + "Desc");
                    rd.AddValue("cost", node.Cost.ToString());
                    rd.AddValue("hideEmpty", "False");
                    rd.AddValue("nodeName", "node_" + node.Id);
                    rd.AddValue("anyToUnlock", "True");
                    rd.AddValue("icon", node.Icon);
                    rd.AddValue("pos", node.Pos);
                    rd.AddValue("scale", "0.6");
                    if (node.Parent != null)
                    {
                        ConfigNode parent = rd.AddNode("Parent");
                        parent.AddValue("parentID", node.Parent);
                        parent.AddValue("lineFrom", "RIGHT");
                        parent.AddValue("lineTo", "LEFT");
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Узел Чертежи не добавлен в дерево: " + e);
            }
        }

        // Постфикс на ResearchAndDevelopment.OnLoad: запись узлов, если сохранение их не знает.
        private static void LoadPostfix(ResearchAndDevelopment __instance)
        {
            try
            {
                int added = 0;
                foreach (Node node in Nodes)
                {
                    if (__instance.GetTechState(node.Id) != null) continue;
                    __instance.SetTechState(node.Id, new ProtoTechNode
                    {
                        techID = node.Id,
                        state = RDTech.State.Unavailable,
                        scienceCost = node.Cost,
                        partsPurchased = new List<AvailablePart>()
                    });
                    added++;
                }
                if (added > 0) Debug.Log("[KerbIgni] Узлов звездолёта добавлено в сохранение: " + added);
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Узлы звездолёта не добавлены в сохранение: " + e);
            }
        }

        // Доклад о чертежах передан по связи или доставлен с аппаратом.
        private void Received(float science, ScienceSubject subject, ProtoVessel vessel, bool reverseEngineered)
        {
            try
            {
                if (subject == null || !subject.id.StartsWith(BlueprintsId + "@") || !Unlock()) return;
                Debug.Log("[KerbIgni] Доклад о чертежах получен, узел " + BlueprintsId + " открыт");
                BlueprintsFinder.Announce(Loc.Blueprints("Received", "The plans have arrived. The starship nodes are in the Research and Development building."));
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Доклад о чертежах не принят: " + e);
            }
        }

        /// <summary>Открывает «Чертежи»: запись узла в состояние Available. Это и есть отметка в сохранении (блок Tech).</summary>
        public static bool Unlock()
        {
            ResearchAndDevelopment rd = ResearchAndDevelopment.Instance;
            if (rd == null) return false;
            ProtoTechNode node = rd.GetTechState(BlueprintsId);
            if (node != null && node.state == RDTech.State.Available) return false;
            if (node == null)
                node = new ProtoTechNode { techID = BlueprintsId, scienceCost = 0, partsPurchased = new List<AvailablePart>() };
            node.state = RDTech.State.Available;
            rd.UnlockProtoTechNode(node);
            ResearchAndDevelopment.RefreshTechTreeUI();
            return true;
        }

        public static bool IsUnlocked()
        {
            ResearchAndDevelopment rd = ResearchAndDevelopment.Instance;
            if (rd == null) return true; // песочница: узлов нет, искать нечего
            ProtoTechNode node = rd.GetTechState(BlueprintsId);
            return node != null && node.state == RDTech.State.Available;
        }
    }
}
