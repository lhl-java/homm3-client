using System;
using System.Collections.Generic;
using Homm3.Network;
using UnityEngine;
using UnityEngine.UI;

namespace Homm3.UI
{
    /// <summary>
    /// Simultaneous-Turn Daoist Spring Festival Overworld Strategy Map (HOMM3 mobile exploration).
    /// Displays 7 interactive POI nodes over bg_overworld_spring_map.jpg + live multiplayer hero tokens.
    /// </summary>
    public sealed class OverworldMapView : MonoBehaviour
    {
        private RuntimeArtLoader _art;
        private Font _font;
        private Image _mapBg;
        private RectTransform _nodesLayer;
        private Text _summaryBanner;
        private readonly Dictionary<string, Button> _nodeButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Text> _nodeLabels = new Dictionary<string, Text>();
        private readonly Dictionary<string, Image> _nodeBgs = new Dictionary<string, Image>();

        public event Action<BattleActionDto> OnActionRequested;
        public event Action OnRequestOpenHexBattle;
        public event Action OnRequestOpenTown;
        public event Action OnRequestOpenCurio;

        public void Initialize(RuntimeArtLoader art, Font font)
        {
            _art = art;
            _font = font;

            var bgGo = new GameObject("OverworldBg");
            bgGo.transform.SetParent(transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            Stretch(bgRt, Vector2.zero, Vector2.one);
            _mapBg = bgGo.AddComponent<Image>();
            _mapBg.color = Color.white;
            _mapBg.raycastTarget = false;
            _art.LoadSprite("bg_overworld_spring_map.jpg", sp => { if (sp != null && _mapBg != null) _mapBg.sprite = sp; });

            var layerGo = new GameObject("OverworldPoiLayer");
            layerGo.transform.SetParent(transform, false);
            _nodesLayer = layerGo.AddComponent<RectTransform>();
            Stretch(_nodesLayer, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.84f));

            var sumGo = new GameObject("OverworldSummaryBanner");
            sumGo.transform.SetParent(transform, false);
            Stretch(sumGo.AddComponent<RectTransform>(), new Vector2(0.06f, 0.125f), new Vector2(0.94f, 0.165f));
            var sumBg = sumGo.AddComponent<Image>();
            sumBg.color = new Color(0.10f, 0.28f, 0.20f, 0.88f);
            sumBg.raycastTarget = false;
            var sumTxtGo = new GameObject("SummaryTxt");
            sumTxtGo.transform.SetParent(sumGo.transform, false);
            Stretch(sumTxtGo.AddComponent<RectTransform>(), new Vector2(0.02f, 0f), new Vector2(0.98f, 1f));
            _summaryBanner = sumTxtGo.AddComponent<Text>();
            _summaryBanner.font = _font;
            _summaryBanner.fontSize = 18;
            _summaryBanner.color = new Color(1f, 0.94f, 0.72f, 1f);
            _summaryBanner.alignment = TextAnchor.MiddleCenter;
            _summaryBanner.raycastTarget = false;
            _summaryBanner.text = "同步回合大地图：点击灵矿抢占产金 · 点击仙山主城建楼募兵 · 清剿妖卫营得神兵再战年兽！";
        }

        public void ApplySnapshot(RoomSnapshotDto snap)
        {
            if (snap == null || snap.overworld_nodes == null) return;
            if (_summaryBanner != null)
            {
                int built = 0;
                if (snap.town_buildings != null)
                    for (int b = 0; b < snap.town_buildings.Length; b++)
                        if (snap.town_buildings[b].built) built++;
                string artText = (snap.artifacts != null && snap.artifacts.Length > 0) ? string.Join(" / ", snap.artifacts) : "未获神兵（先攻打妖卫营掉落）";
                _summaryBanner.text = $"主城建筑 {built}/4 | 神兵秘宝: {artText} | 点击任意据点同步行动";
            }
            for (int i = 0; i < snap.overworld_nodes.Length; i++)
            {
                var node = snap.overworld_nodes[i];
                if (!_nodeButtons.ContainsKey(node.node_id))
                {
                    CreateNodeButton(node);
                }

                // Count allied heroes currently standing on this POI
                string heroTag = "";
                if (snap.overworld_heroes != null)
                {
                    for (int h = 0; h < snap.overworld_heroes.Length; h++)
                    {
                        if (snap.overworld_heroes[h].node_id == node.node_id)
                            heroTag += $" [{snap.overworld_heroes[h].display_name}]";
                    }
                }

                var lbl = _nodeLabels[node.node_id];
                var bg = _nodeBgs[node.node_id];
                string extra = node.gold_income > 0
                    ? (node.kind == "town" ? $"\n主城建设/募兵 (+{node.gold_income})" : $"\n+{node.gold_income}金/回合")
                    : (node.kind == "curio" ? "\n奇货摊选购"
                    : (node.kind == "altar" ? "\n献祭得祝福"
                    : (node.kind == "camp" ? (node.cleared ? "\n已清剿✓" : "\n先锋战(掉神兵)")
                    : (node.kind == "boss" ? "\n年兽终极决战" : ""))));
                lbl.text = node.name + extra + heroTag;

                if (node.owner_team == 1) bg.color = new Color(0.11f, 0.45f, 0.30f, 0.90f);
                else if (node.owner_team == 2) bg.color = new Color(0.75f, 0.20f, 0.18f, 0.90f);
                else bg.color = new Color(0.78f, 0.58f, 0.18f, 0.90f);
            }
        }

        private void CreateNodeButton(OverworldNodeDto node)
        {
            string capturedId = node.node_id;
            string capturedKind = node.kind;
            var go = new GameObject("POI_" + node.node_id);
            go.transform.SetParent(_nodesLayer, false);
            var rt = go.AddComponent<RectTransform>();
            float cx = Mathf.Clamp01((node.x + 0.5f) / 9f);
            float cy = Mathf.Clamp01(1f - (node.y + 0.5f) / 5f);
            Stretch(rt, new Vector2(cx - 0.085f, cy - 0.10f), new Vector2(cx + 0.085f, cy + 0.10f));

            var img = go.AddComponent<Image>();
            img.color = new Color(0.14f, 0.38f, 0.28f, 0.90f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => HandlePoiTap(capturedId, capturedKind));

            // Real Nano Banana 3 icon thumbnail on every Overworld POI (eliminates plain solid-color rectangles).
            var iconGo = new GameObject("PoiArt");
            iconGo.transform.SetParent(go.transform, false);
            Stretch(iconGo.AddComponent<RectTransform>(), new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.94f));
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            string artFile = PoiArtForKind(node.kind);
            if (_art != null && !string.IsNullOrEmpty(artFile))
                _art.LoadSprite(artFile, sp => { if (sp != null && iconImg != null) iconImg.sprite = sp; });

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            Stretch(txtRt, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.42f));
            var txt = txtGo.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = 15;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            var outl = txtGo.AddComponent<Outline>();
            outl.effectColor = new Color(0.08f, 0.08f, 0.06f, 0.92f);
            outl.effectDistance = new Vector2(1.2f, -1.2f);

            _nodeButtons[node.node_id] = btn;
            _nodeLabels[node.node_id] = txt;
            _nodeBgs[node.node_id] = img;
        }

        private static string PoiArtForKind(string kind)
        {
            switch (kind)
            {
                case "town": return "bg_spring_pavilion.jpg";
                case "mine": return "sku_ingot_drop_skin.png";
                case "curio": return "bundle_spring_fortune_set.png";
                case "altar": return "ui_travelogue_vol1.png";
                case "camp": return "unit_danxia_phoenix.png";
                case "boss": return "boss_nianshou_general.png";
                default: return "bundle_spring_fortune_set.png";
            }
        }

        private void HandlePoiTap(string nodeId, string kind)
        {
            OnActionRequested?.Invoke(new BattleActionDto { type = "overworld_move", node_id = nodeId });
            if (kind == "town")
            {
                OnRequestOpenTown?.Invoke();
            }
            else if (kind == "curio")
            {
                OnRequestOpenCurio?.Invoke();
            }
            else if (kind == "altar")
            {
                OnActionRequested?.Invoke(new BattleActionDto { type = "altar_sacrifice" });
            }
            else if (kind == "camp" || kind == "boss")
            {
                OnRequestOpenHexBattle?.Invoke();
            }
        }

        private static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
