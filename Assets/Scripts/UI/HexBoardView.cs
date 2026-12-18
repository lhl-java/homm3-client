using System;
using System.Collections;
using System.Collections.Generic;
using Homm3.Audio;
using Homm3.Combat;
using Homm3.Network;
using UnityEngine;
using UnityEngine.UI;

namespace Homm3.UI
{
    /// <summary>
    /// Interactive 11x7 Hexagonal Tactical Battlefield for Mobile & Cross-Platform Multiplayer.
    /// Supports tap-to-select, tap reachable green hex to move, tap red enemy to attack/punish exposed feint,
    /// spell targeting mode, real Nano Banana 3 unit sprites, HP/stack badges, and pooled floating damage pops.
    /// </summary>
    public sealed class HexBoardView : MonoBehaviour
    {
        public const int GridW = 11;
        public const int GridH = 7;

        private static readonly Color ColCellIdle = new Color(0.95f, 0.90f, 0.78f, 0.24f);
        private static readonly Color ColCellMove = new Color(0.16f, 0.68f, 0.48f, 0.56f);
        private static readonly Color ColCellAttack = new Color(0.84f, 0.22f, 0.18f, 0.62f);
        private static readonly Color ColCellHazard = new Color(0.94f, 0.52f, 0.14f, 0.52f);
        private static readonly Color ColCellSelected = new Color(0.95f, 0.78f, 0.24f, 0.72f);
        private static readonly Color ColCellSpell = new Color(0.85f, 0.36f, 0.12f, 0.42f);

        private sealed class CellVisual
        {
            public int Q;
            public int R;
            public RectTransform Root;
            public Image TileBg;
            public Image UnitPortrait;
            public Image HpBarFill;
            public GameObject HpBarBg;
            public Text BadgeText;
            public Text ExposeTag;
        }

        private RuntimeArtLoader _art;
        private CombatJuiceController _juice;
        private ProceduralSfxPlayer _sfx;
        private Font _font;
        private Image _bgImage;
        private RectTransform _gridContainer;
        private RectTransform _fxLayer;

        private readonly CellVisual[,] _cells = new CellVisual[GridW, GridH];
        private readonly Queue<Text> _damagePopPool = new Queue<Text>(16);

        private RoomSnapshotDto _snap;
        private string _localPlayerId;
        private string _selectedUnitId;
        private string _pendingSpellId;
        private int _lastEventCount;

        public string SelectedUnitId => _selectedUnitId;
        public event Action<BattleActionDto> OnActionRequested;
        public event Action<string> OnSelectionHintChanged;
        public event Action<HexUnitDto> OnUnitSelected;

        public void Initialize(RuntimeArtLoader artLoader, CombatJuiceController juice, ProceduralSfxPlayer sfx, Font font)
        {
            _art = artLoader;
            _juice = juice;
            _sfx = sfx;
            _font = font;

            var bgGo = new GameObject("ArenaBackground");
            bgGo.transform.SetParent(transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            Stretch(bgRt, Vector2.zero, Vector2.one);
            _bgImage = bgGo.AddComponent<Image>();
            _bgImage.color = Color.white;
            _bgImage.preserveAspect = false;
            _bgImage.raycastTarget = false;
            _art.LoadSprite("bg_hex_battle_spring_sanctuary.jpg", sp => { if (sp != null && _bgImage != null) _bgImage.sprite = sp; });

            var gridGo = new GameObject("HexGrid11x7");
            gridGo.transform.SetParent(transform, false);
            _gridContainer = gridGo.AddComponent<RectTransform>();
            // Align cleanly above the Unit Inspector Strip and below the Boss Bark strip
            Stretch(_gridContainer, new Vector2(0.06f, 0.165f), new Vector2(0.94f, 0.85f));

            BuildHexCells();

            var fxGo = new GameObject("DamagePopLayer");
            fxGo.transform.SetParent(transform, false);
            _fxLayer = fxGo.AddComponent<RectTransform>();
            Stretch(_fxLayer, new Vector2(0.06f, 0.165f), new Vector2(0.94f, 0.85f));
        }

        public void SetSpellTargetMode(string spellId)
        {
            _pendingSpellId = spellId;
            if (!string.IsNullOrEmpty(spellId))
            {
                OnSelectionHintChanged?.Invoke(spellId == "spell_fire_rain"
                    ? "法术瞄准【离火焚阵】：点击任意六边形释放持续火阵（触发AI 0.4s躲避延迟）"
                    : "法术瞄准【甘露回春】：点击己方任意兵堆恢复 35% 气血/救人");
            }
            RefreshVisuals();
        }

        public void ApplySnapshot(RoomSnapshotDto snap, string localPlayerId)
        {
            _snap = snap;
            _localPlayerId = localPlayerId;

            // Auto-select first alive unacted unit owned by local player if none selected
            var curSel = FindUnit(_selectedUnitId);
            if (curSel == null || !curSel.alive || (curSel.owner_id == _localPlayerId && curSel.has_acted))
            {
                string fallback = curSel != null && curSel.alive ? curSel.unit_id : null;
                if (_snap != null && _snap.units != null)
                {
                    for (int i = 0; i < _snap.units.Length; i++)
                    {
                        var u = _snap.units[i];
                        if (u.alive && u.owner_id == _localPlayerId && !u.has_acted)
                        {
                            fallback = u.unit_id;
                            break;
                        }
                    }
                    if (fallback == null)
                    {
                        for (int i = 0; i < _snap.units.Length; i++)
                        {
                            var u = _snap.units[i];
                            if (u.alive && u.owner_id == _localPlayerId) { fallback = u.unit_id; break; }
                        }
                    }
                }
                _selectedUnitId = fallback;
            }
            OnUnitSelected?.Invoke(FindUnit(_selectedUnitId));

            // Spawn floating damage pops, SFX & combat juice for newly arrived combat events
            if (_snap != null && _snap.recent_events != null && _snap.recent_events.Length > 0)
            {
                var latest = _snap.recent_events[_snap.recent_events.Length - 1];
                if (_snap.recent_events.Length != _lastEventCount || latest.type == "damage" || latest.type == "spell_heal")
                {
                    _lastEventCount = _snap.recent_events.Length;
                    if (latest.type == "damage" && !string.IsNullOrEmpty(latest.target))
                    {
                        var targetU = FindUnit(latest.target);
                        if (targetU != null)
                        {
                            SpawnFloatingPop(targetU.q, targetU.r, latest.crit ? $"-{latest.value} 暴击!" : $"-{latest.value}", latest.crit ? new Color(1f, 0.85f, 0.15f) : new Color(1f, 0.35f, 0.28f));
                            if (_juice != null) _juice.TriggerFeedback(latest.crit ? JuiceTier.Large : JuiceTier.Medium);
                            if (_sfx != null) _sfx.Play(latest.crit ? SfxKind.Crit : SfxKind.Hit);
                        }
                    }
                    else if (latest.type == "spell_heal" && !string.IsNullOrEmpty(latest.target))
                    {
                        var targetU = FindUnit(latest.target);
                        if (targetU != null)
                        {
                            SpawnFloatingPop(targetU.q, targetU.r, $"+{latest.value} 回春", new Color(0.32f, 0.96f, 0.58f));
                            if (_sfx != null) _sfx.Play(SfxKind.SpellHeal);
                        }
                    }
                    else if (latest.type == "move" && _sfx != null)
                    {
                        _sfx.Play(SfxKind.Move);
                    }
                    else if (latest.type == "emote" && _sfx != null)
                    {
                        _sfx.Play(SfxKind.Emote);
                    }
                    else if ((latest.type == "mine_captured" || latest.type == "build_town" || latest.type == "buy_curio") && _sfx != null)
                    {
                        _sfx.Play(SfxKind.Coin);
                    }
                    else if (latest.type == "victory" && _sfx != null)
                    {
                        _sfx.Play(SfxKind.Victory);
                    }
                }
            }

            RefreshVisuals();
        }

        private void BuildHexCells()
        {
            float cellW = 1f / (GridW + 0.55f);
            float cellH = 1f / GridH;
            for (int r = 0; r < GridH; r++)
            {
                float oddShift = (r % 2 == 1) ? cellW * 0.5f : 0f;
                for (int q = 0; q < GridW; q++)
                {
                    int cq = q, cr = r;
                    var go = new GameObject($"Hex_{q}_{r}");
                    go.transform.SetParent(_gridContainer, false);
                    var rt = go.AddComponent<RectTransform>();
                    float xMin = q * cellW + oddShift + 0.003f;
                    float yMax = 1f - r * cellH - 0.004f;
                    float xMax = xMin + cellW - 0.006f;
                    float yMin = yMax - cellH + 0.008f;
                    Stretch(rt, new Vector2(xMin, yMin), new Vector2(xMax, yMax));

                    var tileBg = go.AddComponent<Image>();
                    tileBg.color = ColCellIdle;

                    var btn = go.AddComponent<Button>();
                    btn.onClick.AddListener(() => OnCellTapped(cq, cr));

                    // Unit portrait sprite
                    var portGo = new GameObject("UnitSprite");
                    portGo.transform.SetParent(go.transform, false);
                    var portRt = portGo.AddComponent<RectTransform>();
                    Stretch(portRt, new Vector2(0.06f, 0.18f), new Vector2(0.94f, 0.98f));
                    var portImg = portGo.AddComponent<Image>();
                    portImg.preserveAspect = true;
                    portImg.raycastTarget = false;
                    portImg.enabled = false;

                    // HP bar background & fill
                    var hpBgGo = new GameObject("HpBg");
                    hpBgGo.transform.SetParent(go.transform, false);
                    var hpBgRt = hpBgGo.AddComponent<RectTransform>();
                    Stretch(hpBgRt, new Vector2(0.08f, 0.03f), new Vector2(0.92f, 0.14f));
                    var hpBgImg = hpBgGo.AddComponent<Image>();
                    hpBgImg.color = new Color(0.12f, 0.10f, 0.08f, 0.85f);
                    hpBgImg.raycastTarget = false;

                    var hpFillGo = new GameObject("HpFill");
                    hpFillGo.transform.SetParent(hpBgGo.transform, false);
                    var hpFillRt = hpFillGo.AddComponent<RectTransform>();
                    Stretch(hpFillRt, Vector2.zero, Vector2.one);
                    var hpFillImg = hpFillGo.AddComponent<Image>();
                    hpFillImg.color = new Color(0.18f, 0.82f, 0.45f, 1f);
                    hpFillImg.raycastTarget = false;
                    hpBgGo.SetActive(false);

                    // Stack count + element badge
                    var badgeGo = new GameObject("Badge");
                    badgeGo.transform.SetParent(go.transform, false);
                    var badgeRt = badgeGo.AddComponent<RectTransform>();
                    Stretch(badgeRt, new Vector2(0.02f, 0.12f), new Vector2(0.98f, 0.36f));
                    var badgeTxt = badgeGo.AddComponent<Text>();
                    badgeTxt.font = _font;
                    badgeTxt.fontSize = 15;
                    badgeTxt.fontStyle = FontStyle.Bold;
                    badgeTxt.color = Color.white;
                    badgeTxt.alignment = TextAnchor.LowerCenter;
                    badgeTxt.raycastTarget = false;

                    // Exposed feint punish tag (+35% crit!)
                    var expGo = new GameObject("ExposeTag");
                    expGo.transform.SetParent(go.transform, false);
                    var expRt = expGo.AddComponent<RectTransform>();
                    Stretch(expRt, new Vector2(0f, 0.72f), new Vector2(1f, 1f));
                    var expTxt = expGo.AddComponent<Text>();
                    expTxt.font = _font;
                    expTxt.fontSize = 14;
                    expTxt.fontStyle = FontStyle.Bold;
                    expTxt.color = new Color(1f, 0.92f, 0.18f, 1f);
                    expTxt.alignment = TextAnchor.UpperCenter;
                    expTxt.raycastTarget = false;

                    _cells[q, r] = new CellVisual
                    {
                        Q = q,
                        R = r,
                        Root = rt,
                        TileBg = tileBg,
                        UnitPortrait = portImg,
                        HpBarFill = hpFillImg,
                        HpBarBg = hpBgGo,
                        BadgeText = badgeTxt,
                        ExposeTag = expTxt
                    };
                }
            }
        }

        private void RefreshVisuals()
        {
            if (_snap == null) return;
            var selected = FindUnit(_selectedUnitId);
            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            for (int r = 0; r < GridH; r++)
            {
                for (int q = 0; q < GridW; q++)
                {
                    var cell = _cells[q, r];
                    cell.UnitPortrait.enabled = false;
                    cell.HpBarBg.SetActive(false);
                    cell.BadgeText.text = "";
                    cell.ExposeTag.text = "";

                    Color bg = ColCellIdle;
                    if (!string.IsNullOrEmpty(_pendingSpellId))
                    {
                        bg = ColCellSpell;
                    }
                    else if (IsInHazard(q, r))
                    {
                        bg = ColCellHazard;
                        cell.BadgeText.text = "火阵";
                    }

                    var unit = FindUnitAt(q, r);
                    if (unit != null && unit.alive)
                    {
                        cell.UnitPortrait.enabled = true;
                        cell.UnitPortrait.color = unit.has_acted ? new Color(0.68f, 0.68f, 0.68f, 0.92f) : Color.white;
                        string spriteFile = (string.IsNullOrEmpty(unit.sprite_key) ? "hero_spring_caishen" : unit.sprite_key) + ".png";
                        var targetImg = cell.UnitPortrait;
                        _art.LoadSprite(spriteFile, sp => { if (sp != null && targetImg != null) targetImg.sprite = sp; });

                        cell.HpBarBg.SetActive(true);
                        float hpRatio = unit.max_hp > 0 ? Mathf.Clamp01((float)unit.hp / unit.max_hp) : 0f;
                        cell.HpBarFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
                        cell.HpBarFill.color = unit.team == 1 ? new Color(0.16f, 0.80f, 0.45f, 1f) : new Color(0.88f, 0.24f, 0.20f, 1f);

                        string elemCn = ElementToCn(unit.element);
                        string stateTag = unit.defending ? "[防]" : (unit.waiting ? "[蓄]" : (unit.has_acted ? "✓" : ""));
                        cell.BadgeText.text = $"{elemCn}x{Mathf.Max(1, unit.stack_count)}{stateTag}";

                        if (unit.exposed_until_ms > nowMs)
                        {
                            cell.ExposeTag.text = "破绽+35%!";
                        }

                        if (selected != null && unit.unit_id == selected.unit_id)
                        {
                            bg = ColCellSelected;
                        }
                        else if (selected != null && unit.team != selected.team)
                        {
                            int d = HexDist(selected.q, selected.r, q, r);
                            if (d <= Mathf.Max(1, selected.attack_range))
                                bg = ColCellAttack;
                        }
                    }
                    else if (selected != null && selected.owner_id == _localPlayerId && string.IsNullOrEmpty(_pendingSpellId))
                    {
                        int d = HexDist(selected.q, selected.r, q, r);
                        if (d > 0 && d <= Mathf.Max(1, selected.move_range))
                            bg = ColCellMove;
                    }

                    cell.TileBg.color = bg;
                }
            }
        }

        private void OnCellTapped(int q, int r)
        {
            if (_snap == null) return;

            // Spell targeting mode takes priority
            if (!string.IsNullOrEmpty(_pendingSpellId))
            {
                string spell = _pendingSpellId;
                _pendingSpellId = null;
                var unitAt = FindUnitAt(q, r);
                OnActionRequested?.Invoke(new BattleActionDto
                {
                    type = "cast_spell",
                    skill_id = spell,
                    target_id = unitAt != null ? unitAt.unit_id : "",
                    q = q,
                    r = r
                });
                RefreshVisuals();
                return;
            }

            var tappedUnit = FindUnitAt(q, r);
            var selected = FindUnit(_selectedUnitId);

            // Tap any alive unit -> inspect it; if own unit, also select it for action
            if (tappedUnit != null && tappedUnit.alive && tappedUnit.owner_id == _localPlayerId)
            {
                _selectedUnitId = tappedUnit.unit_id;
                if (_sfx != null) _sfx.Play(SfxKind.Tap);
                OnUnitSelected?.Invoke(tappedUnit);
                OnSelectionHintChanged?.Invoke($"已选中【{tappedUnit.name}】({ElementToCn(tappedUnit.element)}) 血量 {tappedUnit.hp}/{tappedUnit.max_hp} · 移动 {tappedUnit.move_range} 格 · 射程 {tappedUnit.attack_range} 格");
                RefreshVisuals();
                return;
            }

            if (selected == null || !selected.alive || selected.owner_id != _localPlayerId)
            {
                OnSelectionHintChanged?.Invoke("请先点击你的己方道兵（绿色血条）再行动");
                return;
            }

            // Tap enemy unit -> attack (or auto-punish if exposed)
            if (tappedUnit != null && tappedUnit.alive && tappedUnit.team != selected.team)
            {
                int d = HexDist(selected.q, selected.r, q, r);
                if (d > Mathf.Max(1, selected.attack_range))
                {
                    OnSelectionHintChanged?.Invoke($"目标距离 {d} 格，超出当前射程（{selected.attack_range} 格），请先点击绿色六边形靠近！");
                    return;
                }
                long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                string actType = tappedUnit.exposed_until_ms > nowMs ? "feint_punish" : "attack";
                OnActionRequested?.Invoke(new BattleActionDto
                {
                    type = actType,
                    unit_id = selected.unit_id,
                    target_id = tappedUnit.unit_id
                });
                return;
            }

            // Tap empty reachable hex -> move
            int moveDist = HexDist(selected.q, selected.r, q, r);
            if (moveDist > 0 && moveDist <= Mathf.Max(1, selected.move_range))
            {
                OnActionRequested?.Invoke(new BattleActionDto
                {
                    type = "move",
                    unit_id = selected.unit_id,
                    q = q,
                    r = r
                });
            }
        }

        private void SpawnFloatingPop(int q, int r, string text, Color col)
        {
            if (_fxLayer == null || q < 0 || q >= GridW || r < 0 || r >= GridH) return;
            Text pop = _damagePopPool.Count > 0 ? _damagePopPool.Dequeue() : CreatePopText();
            pop.gameObject.SetActive(true);
            pop.text = text;
            pop.color = col;
            var cellRt = _cells[q, r].Root;
            pop.rectTransform.anchorMin = cellRt.anchorMin;
            pop.rectTransform.anchorMax = cellRt.anchorMax;
            pop.rectTransform.anchoredPosition = Vector2.zero;
            StartCoroutine(AnimatePopRoutine(pop));
        }

        private Text CreatePopText()
        {
            var go = new GameObject("DmgPop");
            go.transform.SetParent(_fxLayer, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = 24;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            return t;
        }

        private IEnumerator AnimatePopRoutine(Text pop)
        {
            float elapsed = 0f;
            const float dur = 0.75f;
            Color startCol = pop.color;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                pop.rectTransform.anchoredPosition = new Vector2(0f, 52f * u);
                pop.color = new Color(startCol.r, startCol.g, startCol.b, 1f - u * u);
                yield return null;
            }
            pop.gameObject.SetActive(false);
            _damagePopPool.Enqueue(pop);
        }

        private bool IsInHazard(int q, int r)
        {
            if (_snap == null || _snap.hazards == null) return false;
            for (int i = 0; i < _snap.hazards.Length; i++)
            {
                var h = _snap.hazards[i];
                if (h.center == null) continue;
                float dx = q - h.center.x;
                float dy = r - h.center.y;
                if (dx * dx + dy * dy <= h.radius * h.radius) return true;
            }
            return false;
        }

        private HexUnitDto FindUnit(string id)
        {
            if (string.IsNullOrEmpty(id) || _snap == null || _snap.units == null) return null;
            for (int i = 0; i < _snap.units.Length; i++)
                if (_snap.units[i].unit_id == id) return _snap.units[i];
            return null;
        }

        private HexUnitDto FindUnitAt(int q, int r)
        {
            if (_snap == null || _snap.units == null) return null;
            for (int i = 0; i < _snap.units.Length; i++)
                if (_snap.units[i].alive && _snap.units[i].q == q && _snap.units[i].r == r) return _snap.units[i];
            return null;
        }

        public static int HexDist(int q1, int r1, int q2, int r2)
        {
            int x1 = q1 - (r1 - (r1 & 1)) / 2;
            int z1 = r1;
            int y1 = -x1 - z1;
            int x2 = q2 - (r2 - (r2 & 1)) / 2;
            int z2 = r2;
            int y2 = -x2 - z2;
            return (Mathf.Abs(x1 - x2) + Mathf.Abs(y1 - y2) + Mathf.Abs(z1 - z2)) / 2;
        }

        private static string ElementToCn(string e)
        {
            switch (e)
            {
                case "metal": return "金";
                case "wood": return "木";
                case "earth": return "土";
                case "water": return "水";
                case "fire": return "火";
                default: return "灵";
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
