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
        private readonly Dictionary<string, Button> _nodeButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Text> _nodeLabels = new Dictionary<string, Text>();
        private readonly Dictionary<string, Image> _nodeBgs = new Dictionary<string, Image>();

        public event Action<BattleActionDto> OnActionRequested;
        public event Action OnRequestOpenHexBattle;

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
            Stretch(_nodesLayer, new Vector2(0.04f, 0.12f), new Vector2(0.96f, 0.88f));
        }

        public void ApplySnapshot(RoomSnapshotDto snap)
        {
            if (snap == null || snap.overworld_nodes == null) return;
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
                string extra = node.gold_income > 0 ? $"\n+{node.gold_income}金/回合" : (node.kind == "town" ? "\n点击募兵" : (node.kind == "camp" || node.kind == "boss" ? "\n点击开战" : ""));
                lbl.text = node.name + extra + heroTag;

                if (node.owner_team == 1) bg.color = new Color(0.11f, 0.45f, 0.30f, 0.88f);
                else if (node.owner_team == 2) bg.color = new Color(0.75f, 0.20f, 0.18f, 0.88f);
                else bg.color = new Color(0.78f, 0.58f, 0.18f, 0.88f);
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
            img.color = new Color(0.14f, 0.38f, 0.28f, 0.88f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => HandlePoiTap(capturedId, capturedKind));

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            Stretch(txtRt, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f));
            var txt = txtGo.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = 18;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;

            _nodeButtons[node.node_id] = btn;
            _nodeLabels[node.node_id] = txt;
            _nodeBgs[node.node_id] = img;
        }

        private void HandlePoiTap(string nodeId, string kind)
        {
            OnActionRequested?.Invoke(new BattleActionDto { type = "overworld_move", node_id = nodeId });
            if (kind == "town")
            {
                OnActionRequested?.Invoke(new BattleActionDto { type = "recruit_stack" });
            }
            else if (kind == "curio")
            {
                OnActionRequested?.Invoke(new BattleActionDto { type = "buy_curio", item_id = "curio_crit_scroll" });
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
