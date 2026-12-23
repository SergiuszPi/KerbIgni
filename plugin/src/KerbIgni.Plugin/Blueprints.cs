using System;
using System.Collections.Generic;
using HarmonyLib;
using KSP.Localization;
using KSP.UI.Screens;
using RUI.Icons.Simple;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Узлы технологий звездолёта (этап 6, DEVELOPMENT.md §10): «Чертежи» с ценой 0, который открывает только кербонавт у
    /// развалин (BlueprintsFinder), и узлы за науку: теория антиматерии, от неё производство и хранение, за хранением двигатель;
    /// теория термояда, за ней добыча гелия-3 и реактор;
    /// теория гравитации с искусственной гравитацией и теория антигравитации, за которой ничего нет. Пока теория не изучена, всё за ней скрыто (постфикс на RDNode.UpdateGraphics). Дерево не подменяется файлом TechTree.cfg:
    /// это сломало бы чужие моды, правящие дерево, поэтому узлы добавляет постфикс Harmony на RDTechTree.GetTechNodesFromDB.
    /// Второй постфикс, на ResearchAndDevelopment.OnLoad, кладёт запись узлов в состоянии Unavailable в старых сохранениях:
    /// у них нет блока Tech для нового узла, и RDTech.Start падает с NullReferenceException на GetTechState(id).state (§7).
    /// Постфиксы не возвращают ничего и не трогают чужое: ошибка пишется в журнал, игра идёт дальше без нашего узла.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class BlueprintsPatch : MonoBehaviour
    {
        public const string BlueprintsId = "kerbIgniBlueprints", DriveId = "kerbIgniDrive", FuelId = "kerbIgniFuel",
            ConverterId = "kerbIgniConverter", TheoryId = "kerbIgniAntimatterTheory",
            FusionTheoryId = "kerbIgniFusionTheory", HeliumId = "kerbIgniHelium",
            GravityTheoryId = "kerbIgniGravityTheory", GravityId = "kerbIgniGravity", AntigravityId = "kerbIgniAntigravity",
            ReactorId = "kerbIgniReactor";

        // Стоковый узел «Перспективные исследования»: без него учёные чертежи не понимают (решено автором 2026-12-23).
        private const string ScienceId = "experimentalScience";

        private struct Node
        {
            public string Id, Name, Icon, Parent, Pos;
            // Теория, без которой узел не виден; null - узел виден всегда.
            public string Theory;
            public int Cost;
        }

        // Высоты подобраны под стоковый узел ScienceId (-952; 963,9): линия от него к «Чертежам» прямая.
        // Значки свои (tools/MapGen/NodeIcons.cs): имя с «/» игра читает как путь к картинке в GameData.
        // Позиции правее самых дальних узлов стокового дерева (у них x = -952). Шаг как у него: 190 между столбцами и 70 между
        // строками (2026-12-23: при 220 и 150-200 ветки расползались по экрану, замечено автором).
        private static readonly Node[] Nodes =
        {
            new Node { Id = BlueprintsId, Name = "Blueprints", Icon = "KerbIgni/Icons/nodeBlueprints", Parent = ScienceId, Pos = "-760,964,0", Cost = 0 },
            new Node { Id = TheoryId, Name = "AntimatterTheory", Icon = "KerbIgni/Icons/nodeAntimatterTheory", Parent = BlueprintsId, Pos = "-570,1034,0", Cost = 1000 },
            new Node { Id = ConverterId, Name = "Plant", Icon = "KerbIgni/Icons/nodeConverter", Parent = TheoryId, Pos = "-380,1104,0", Cost = 750, Theory = TheoryId },
            new Node { Id = FuelId, Name = "Fuel", Icon = "KerbIgni/Icons/nodeFuel", Parent = TheoryId, Pos = "-380,1034,0", Cost = 500, Theory = TheoryId },
            new Node { Id = DriveId, Name = "Drive", Icon = "KerbIgni/Icons/nodeDrive", Parent = FuelId, Pos = "-190,1034,0", Cost = 1500, Theory = TheoryId },
            new Node { Id = FusionTheoryId, Name = "FusionTheory", Icon = "KerbIgni/Icons/nodeFusionTheory", Parent = BlueprintsId, Pos = "-570,964,0", Cost = 1000 },
            new Node { Id = HeliumId, Name = "Helium", Icon = "KerbIgni/Icons/nodeHelium", Parent = FusionTheoryId, Pos = "-380,964,0", Cost = 300, Theory = FusionTheoryId },
            new Node { Id = ReactorId, Name = "Reactor", Icon = "KerbIgni/Icons/nodeReactor", Parent = HeliumId, Pos = "-190,964,0", Cost = 2000, Theory = FusionTheoryId },
            new Node { Id = GravityTheoryId, Name = "GravityTheory", Icon = "KerbIgni/Icons/nodeGravityTheory", Parent = BlueprintsId, Pos = "-570,894,0", Cost = 1000 },
            new Node { Id = GravityId, Name = "Gravity", Icon = "KerbIgni/Icons/nodeGravity", Parent = GravityTheoryId, Pos = "-380,894,0", Cost = 1000, Theory = GravityTheoryId },
            // Шутка (решено автором 2026-12-22): после изучения только сообщение, узлов за ним нет.
            new Node { Id = AntigravityId, Name = "Antigravity", Icon = "KerbIgni/Icons/nodeAntigravity", Parent = BlueprintsId, Pos = "-570,824,0", Cost = 1000 },
        };

        private void Awake()
        {
            // Аддон один на всю игру: доклад принимают и в полёте, и при возвращении аппарата.
            DontDestroyOnLoad(this);
            GameEvents.OnScienceRecieved.Add(Received);
            GameEvents.OnTechnologyResearched.Add(Researched);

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

                var graphics = AccessTools.Method(typeof(RDNode), "UpdateGraphics");
                if (graphics == null) Debug.LogError("[KerbIgni] Нет метода RDNode.UpdateGraphics: узлы за теорией будут видны сразу");
                else harmony.Patch(graphics, postfix: new HarmonyMethod(typeof(BlueprintsPatch), nameof(GraphicsPostfix)));

                var warmup = AccessTools.Method(typeof(RDNode), "Warmup");
                if (warmup == null) Debug.LogError("[KerbIgni] Нет метода RDNode.Warmup: выводы теорий в описании узла не останутся");
                else harmony.Patch(warmup, postfix: new HarmonyMethod(typeof(BlueprintsPatch), nameof(WarmupPostfix)));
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
                    // Чужой мод мог убрать стоковый узел: ссылка в никуда уронила бы дерево.
                    if (node.Parent != null && (node.Parent != ScienceId || have.Contains(ScienceId)))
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

        // Постфикс на RDNode.UpdateGraphics: скрывает узел, пока не изучена его теория (решено автором 2026-12-23: иначе
        // заранее видно, за какой теорией ничего нет). Игра зовёт этот метод при открытии окна и для всех узлов после
        // каждого исследования, поэтому узлы появляются сразу. Сама игра без изученного предка узел только гасит (FADED).
        private static void GraphicsPostfix(RDNode __instance)
        {
            try
            {
                if (__instance.tech == null) return;
                Studied(__instance);
                string id = __instance.tech.techID;
                if (id == BlueprintsId)
                {
                    // Игра гасит и изученный узел, если не изучен предок, а чертежи уже найдены.
                    if (IsResearched(id)) __instance.SetButtonState(RDNode.State.RESEARCHED);
                    return;
                }
                if (!IsHidden(id)) return;
                __instance.SetButtonState(RDNode.State.HIDDEN);
                // Линии к узлу - свои объекты, вместе со значком они не скрываются.
                __instance.ShowArrows(false, __instance.controller.gridArea.LineMaterialGray, null);
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Узел звездолёта не скрыт: " + e);
            }
        }

        // Игра переписывает описание узла из дерева при каждом Warmup, в том числе сразу после исследования, перед показом
        // панели справа: поэтому дописывать приходится и здесь.
        private static void WarmupPostfix(RDNode __instance)
        {
            try
            {
                if (__instance.tech != null) Studied(__instance);
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Описание изученного узла не дополнено: " + e);
            }
        }

        private static Icon _dead;

        // Изученный узел с выводом (теории и антигравитация): вывод из всплывающего окна остаётся в описании справа, а
        // антигравитация получает перечёркнутый красный значок.
        private static void Studied(RDNode rdNode)
        {
            foreach (Node node in Nodes)
            {
                if (node.Id != rdNode.tech.techID) continue;
                if (node.Id == BlueprintsId)
                {
                    if (ResearchAndDevelopment.Instance != null && ScienceTitle != null)
                        rdNode.description = Loc.Blueprints("BlueprintsDesc", "") + "\n\n" + Verdict();
                    return;
                }
                string result = Loc.Blueprints(node.Name + "Result", null);
                if (result == null || ResearchAndDevelopment.Instance == null || !IsResearched(node.Id)) return;
                rdNode.description = Loc.Blueprints(node.Name + "Desc", "") + "\n\n" + result;
                if (node.Id != AntigravityId) return;
                if (_dead == null)
                {
                    Texture2D texture = GameDatabase.Instance.GetTexture("KerbIgni/Icons/nodeAntigravityDead", false);
                    if (texture == null) return;
                    _dead = new Icon("nodeAntigravityDead", texture);
                }
                rdNode.icon = _dead;
                if (rdNode.graphics != null) rdNode.SetIconState(_dead);
                return;
            }
        }

        // Скрыт узел за неизученной теорией, а пока учёные не понимают чертежи - и сами теории. Изученное не прячется.
        private static bool IsHidden(string id)
        {
            foreach (Node node in Nodes)
            {
                if (node.Id != id) continue;
                if (node.Theory != null) return !IsBranchOpen(node.Theory);
                return node.Parent == BlueprintsId && !Understood && !IsBranchOpen(id);
            }
            return false;
        }

        // Заголовок стокового узла на языке игры или null, если узла в дереве нет. Дерево берётся из базы после патчей
        // ModuleManager, один раз: оно меняется только перезапуском.
        private static string _scienceTitle;
        private static bool _scienceSought;

        private static string ScienceTitle
        {
            get
            {
                if (_scienceSought) return _scienceTitle;
                _scienceSought = true;
                foreach (ConfigNode tree in GameDatabase.Instance.GetConfigNodes("TechTree"))
                    foreach (ConfigNode n in tree.GetNodes("RDNode"))
                        if (n.GetValue("id") == ScienceId) _scienceTitle = Localizer.Format(n.GetValue("title"));
                return _scienceTitle;
            }
        }

        private static bool Understood => ScienceTitle == null || IsResearched(ScienceId);

        // Что учёные говорят о чертежах: пока не понимают или уже поняли.
        private static string Verdict()
            => Understood
                ? Loc.Blueprints("BlueprintsUnderstood", "The scientists have worked out which way up the drawings go.")
                : string.Format(Loc.Blueprints("BlueprintsPuzzle", "These are drawings. {0} is needed."), ScienceTitle);

        private static void Popup(string id, string title, string text)
        {
            var centre = new Vector2(0.5f, 0.5f);
            PopupDialog.SpawnPopupDialog(centre, centre, id, title, text, "OK", false, HighLogic.UISkin);
        }

        // Ветка открыта, если изучена теория или любой узел за ней. Второе - для сохранений, где узлы изучены до появления
        // теории (до 2026-12-23): изученное прятать нельзя, а скрытый узел перед ним оставил бы линию из пустоты.
        private static bool IsBranchOpen(string theory)
        {
            if (IsResearched(theory)) return true;
            foreach (Node node in Nodes)
                if (node.Theory == theory && IsResearched(node.Id)) return true;
            return false;
        }

        internal static bool IsResearched(string id)
        {
            ResearchAndDevelopment rd = ResearchAndDevelopment.Instance;
            if (rd == null) return true;
            ProtoTechNode node = rd.GetTechState(id);
            return node != null && node.state == RDTech.State.Available;
        }

        // Доклад о чертежах передан по связи или доставлен с аппаратом.
        private void Received(float science, ScienceSubject subject, ProtoVessel vessel, bool reverseEngineered)
        {
            try
            {
                if (subject == null || !subject.id.StartsWith(BlueprintsId + "@") || !Unlock()) return;
                Debug.Log("[KerbIgni] Доклад о чертежах получен, узел " + BlueprintsId + " открыт");
                BlueprintsFinder.Announce(Loc.Blueprints("Received", "The plans have arrived. The starship nodes are in the Research and Development building."));
                if (!Understood) Popup(BlueprintsId, Loc.Blueprints("BlueprintsTitle", "Blueprints"), Verdict());
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Доклад о чертежах не принят: " + e);
            }
        }

        // Сообщение после изучения узла: есть там, где есть текст «<имя узла>Result» (теории и шуточная антигравитация).
        private void Researched(GameEvents.HostTargetAction<RDTech, RDTech.OperationResult> result)
        {
            try
            {
                if (result.target != RDTech.OperationResult.Successful || result.host == null) return;
                if (result.host.techID == ScienceId && IsUnlocked())
                {
                    Popup(BlueprintsId, Loc.Blueprints("BlueprintsTitle", "Blueprints"), Verdict());
                    return;
                }
                foreach (Node node in Nodes)
                {
                    if (node.Id != result.host.techID) continue;
                    string text = Loc.Blueprints(node.Name + "Result", null);
                    if (text == null) return;
                    Popup(node.Id, Loc.Blueprints(node.Name + "Title", node.Name), text);
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Сообщение после изучения узла не показано: " + e);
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

        // В песочнице R&D нет, и IsResearched отвечает «да»: искать нечего.
        public static bool IsUnlocked() => IsResearched(BlueprintsId);
    }
}
