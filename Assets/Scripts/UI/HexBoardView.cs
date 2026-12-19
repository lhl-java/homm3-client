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
    /// Implements GameDev 5-dim polish:
    /// - True procedural pointy-top hexagonal tiles with subtle Daoist jade-gold border
    /// - Soft figure-ground foot shadows beneath every unit + idle breathing motion
    /// - Full 4-stage UGUI combat impact (squash/stretch, WCAG flash, knockback, real-time hit-stop, trauma^2 board shake)
    /// - Pooled hit-spark particles & overshoot bouncing damage pops (with calligraphy crit emphasis)
    /// - Companion Spirit Pet visual badge orbiting beside local player's hero (0 combat bonus)
    /// </summary>
    public sealed class HexBoardView : MonoBehaviour
    {
        public const int GridW = 11;
        public const int GridH = 7;

        private static readonly Color ColCellIdle = new Color(0.90f, 0.84f, 0.70f, 0.46f);
        private static readonly Color ColCellMove = new Color(0.16f, 0.72f, 0.50f, 0.68f);
        private static readonly Color ColCellAttack = new Color(0.86f, 0.22f, 0.18f, 0.74f);
        private static readonly Color ColCellHazard = new Color(0.95f, 0.50f, 0.14f, 0.66f);
        private static readonly Color ColCellSelected = new Color(0.98f, 0.80f, 0.22f, 0.84f);
        private static readonly Color ColCellSpell = new Color(0.88f, 0.36f, 0.12f, 0.54f);

        private sealed class CellVisual
        {
            public int Q;
            public int R;
            public RectTransform Root;
            public Image TileBg;
            public Image FootShadow;
            public RectTransform PortraitRt;
            public Image UnitPortrait;
            public Image PetBadge;
            public Image HpBarFill;
            public GameObject HpBarBg;
            public Text BadgeText;
            public Text ExposeTag;
            public bool HasAliveUnit;
            public bool IsActiveUnit;
        }

        private RuntimeArtLoader _art;
        private CombatJuiceController _juice;
        private ProceduralSfxPlayer _sfx;
        private Font _font;
        private Image _bgImage;
        private RectTransform _boardShakePivot;
        private RectTransform _gridContainer;
        private RectTransform _fxLayer;

        private Sprite _hexTileSprite;
        private Sprite _footShadowSprite;
        private Sprite _sparkSprite;

        private readonly CellVisual[,] _cells = new CellVisual[GridW, GridH];
        private readonly Queue<Text> _damagePopPool = new Queue<Text>(16);
        private readonly Queue<Image> _sparkPool = new Queue<Image>(32);
        private readonly Queue<Image> _artVfxPool = new Queue<Image>(8);

        private RoomSnapshotDto _snap;
        private string _localPlayerId;
        private string _selectedUnitId;
        private string _pendingSpellId;
        private string _equippedPetFile = "pet_jade_rabbit_default.png";
        private string _lastEventSignature = "";

        public string SelectedUnitId => _selectedUnitId;
        public event Action<BattleActionDto> OnActionRequested;
        public event Action<string> OnSelectionHintChanged;
        public event Action<HexUnitDto> OnUnitSelected;

        public void SetEquippedPetFile(string petArtFile)
        {
            if (!string.IsNullOrEmpty(petArtFile)) _equippedPetFile = petArtFile;
            RefreshVisuals();
        }

        public void Initialize(RuntimeArtLoader artLoader, CombatJuiceController juice, ProceduralSfxPlayer sfx, Font font)
        {
            _art = artLoader;
            _juice = juice;
            _sfx = sfx;
            _font = font;

            BuildProceduralBoardSprites();

            var bgGo = new GameObject("ArenaBackground");
            bgGo.transform.SetParent(transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            Stretch(bgRt, Vector2.zero, Vector2.one);
            _bgImage = bgGo.AddComponent<Image>();
            _bgImage.color = new Color(0.95f, 0.95f, 0.95f, 1f);
            _bgImage.preserveAspect = false;
            _bgImage.raycastTarget = false;
            _art.LoadSprite("bg_hex_battle_spring_sanctuary.jpg", sp => { if (sp != null && _bgImage != null) _bgImage.sprite = sp; });

            var shakeGo = new GameObject("BoardShakePivot");
            shakeGo.transform.SetParent(transform, false);
            _boardShakePivot = shakeGo.AddComponent<RectTransform>();
            Stretch(_boardShakePivot, new Vector2(0.055f, 0.162f), new Vector2(0.945f, 0.852f));
            if (_juice != null) _juice.SetUiShakePivot(_boardShakePivot);

            var gridGo = new GameObject("HexGrid11x7");
            gridGo.transform.SetParent(_boardShakePivot, false);
            _gridContainer = gridGo.AddComponent<RectTransform>();
            Stretch(_gridContainer, Vector2.zero, Vector2.one);

            BuildHexCells();

            var fxGo = new GameObject("DamagePopAndSparkLayer");
            fxGo.transform.SetParent(_boardShakePivot, false);
            _fxLayer = fxGo.AddComponent<RectTransform>();
            Stretch(_fxLayer, Vector2.zero, Vector2.one);
        }

        private void Update()
        {
            // Subtle idle breathing bob on alive units that can still act (zero allocations).
            float t = Time.unscaledTime;
            for (int r = 0; r < GridH; r++)
            {
                for (int q = 0; q < GridW; q++)
                {
                    var cell = _cells[q, r];
                    if (cell == null || !cell.HasAliveUnit || cell.PortraitRt == null) continue;
                    if (!cell.IsActiveUnit) continue;
                    float bob = 1f + 0.032f * Mathf.Sin(t * 3.4f + q * 0.7f + r * 1.1f);
                    cell.PortraitRt.localScale = new Vector3(1f / Mathf.Sqrt(bob), bob, 1f);
                }
            }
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

            RefreshVisuals();

            // Monotonic event dedup (works accurately even after recent_events ring buffer reaches 16)
            if (_snap != null && _snap.recent_events != null && _snap.recent_events.Length > 0)
            {
                var latest = _snap.recent_events[_snap.recent_events.Length - 1];
                string sig = $"{_snap.round}|{_snap.recent_events.Length}|{latest.type}|{latest.actor_id}|{latest.target}|{latest.value}|{latest.detail}";
                if (sig != _lastEventSignature)
                {
                    _lastEventSignature = sig;
                    TriggerEventFeedback(latest);
                }
            }
        }

        private void TriggerEventFeedback(BattleEventDto latest)
        {
            if (latest.type == "damage" && !string.IsNullOrEmpty(latest.target))
            {
                var targetU = FindUnit(latest.target);
                if (targetU != null && targetU.q >= 0 && targetU.q < GridW && targetU.r >= 0 && targetU.r < GridH)
                {
                    var cell = _cells[targetU.q, targetU.r];
                    var actorU = FindUnit(latest.actor_id);
                    Vector2 knockDir = actorU != null
                        ? new Vector2(targetU.q - actorU.q, actorU.r - targetU.r).normalized * (latest.crit ? 20f : 12f)
                        : new Vector2(targetU.team == 2 ? 14f : -14f, 4f);

                    string popText = latest.crit ? $"暴! -{latest.value}" : $"-{latest.value}";
                    Color popColor = latest.crit ? new Color(1f, 0.88f, 0.16f, 1f) : new Color(1f, 0.34f, 0.26f, 1f);
                    SpawnFloatingPop(targetU.q, targetU.r, popText, popColor, latest.crit);
                    SpawnHitSparks(targetU.q, targetU.r, latest.crit ? 14 : 7, latest.crit ? new Color(1f, 0.85f, 0.22f, 1f) : new Color(1f, 0.48f, 0.26f, 1f));
                    if (latest.crit)
                        SpawnArtVfx(targetU.q, targetU.r, "ui_crit_calligraphy.png", 96f, 0.78f);
                    if (_juice != null)
                        _juice.TriggerUiImpact(latest.crit ? JuiceTier.Large : JuiceTier.Medium, cell.PortraitRt, cell.UnitPortrait, knockDir);
                    if (_sfx != null)
                        _sfx.Play(latest.crit ? SfxKind.Crit : SfxKind.Hit);
                }
            }
            else if (latest.type == "spell_heal" && !string.IsNullOrEmpty(latest.target))
            {
                var targetU = FindUnit(latest.target);
                if (targetU != null)
                {
                    SpawnFloatingPop(targetU.q, targetU.r, $"+{latest.value} 回春", new Color(0.32f, 0.96f, 0.58f, 1f), false);
                    SpawnHitSparks(targetU.q, targetU.r, 8, new Color(0.38f, 0.98f, 0.65f, 1f));
                    if (_sfx != null) _sfx.Play(SfxKind.SpellHeal);
                }
            }
            else if (latest.type == "easter_redpacket" || latest.type == "mine_captured" || latest.type == "camp_cleared")
            {
                SpawnFloatingPop(GridW / 2, GridH / 2, latest.type == "easter_redpacket" ? $"+{latest.value} 财神红包!" : $"+{latest.value} 元宝!", new Color(1f, 0.86f, 0.18f, 1f), true);
                SpawnHitSparks(GridW / 2, GridH / 2, 16, new Color(1f, 0.82f, 0.18f, 1f));
                SpawnArtVfx(GridW / 2, GridH / 2, "sku_ingot_drop_skin.png", 112f, 0.95f);
                if (_sfx != null) _sfx.Play(SfxKind.Coin);
            }
            else if (latest.type == "fever_triggered")
            {
                SpawnFloatingPop(GridW / 2, GridH / 2, "祥瑞狂潮!", new Color(1f, 0.86f, 0.18f, 1f), true);
                SpawnArtVfx(GridW / 2, GridH / 2, "vfx_spring_firecracker.png", 128f, 1.05f);
                if (_sfx != null) _sfx.Play(SfxKind.Crit);
            }
            else if (latest.type == "move" && _sfx != null) _sfx.Play(SfxKind.Move);
            else if (latest.type == "emote" && _sfx != null) _sfx.Play(SfxKind.Emote);
            else if ((latest.type == "build_town" || latest.type == "buy_curio") && _sfx != null) _sfx.Play(SfxKind.Coin);
            else if (latest.type == "victory")
            {
                SpawnArtVfx(GridW / 2, GridH / 2, "vfx_spring_firecracker.png", 148f, 1.25f);
                if (_sfx != null) _sfx.Play(SfxKind.Victory);
            }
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
                    float xMin = q * cellW + oddShift - 0.002f;
                    float yMax = 1f - r * cellH + 0.008f;
                    float xMax = xMin + cellW + 0.004f;
                    float yMin = yMax - cellH - 0.016f;
                    Stretch(rt, new Vector2(xMin, yMin), new Vector2(xMax, yMax));

                    var tileBg = go.AddComponent<Image>();
                    tileBg.sprite = _hexTileSprite;
                    tileBg.color = ColCellIdle;

                    var btn = go.AddComponent<Button>();
                    btn.onClick.AddListener(() => OnCellTapped(cq, cr));

                    // Figure-ground soft foot shadow beneath unit sprite (Dim 5 clarity)
                    var shadowGo = new GameObject("FootShadow");
                    shadowGo.transform.SetParent(go.transform, false);
                    Stretch(shadowGo.AddComponent<RectTransform>(), new Vector2(0.18f, 0.14f), new Vector2(0.82f, 0.34f));
                    var shadowImg = shadowGo.AddComponent<Image>();
                    shadowImg.sprite = _footShadowSprite;
                    shadowImg.color = new Color(0.06f, 0.08f, 0.06f, 0.52f);
                    shadowImg.raycastTarget = false;
                    shadowImg.enabled = false;

                    // Unit portrait sprite
                    var portGo = new GameObject("UnitSprite");
                    portGo.transform.SetParent(go.transform, false);
                    var portRt = portGo.AddComponent<RectTransform>();
                    Stretch(portRt, new Vector2(0.08f, 0.19f), new Vector2(0.92f, 0.96f));
                    var portImg = portGo.AddComponent<Image>();
                    portImg.preserveAspect = true;
                    portImg.raycastTarget = false;
                    portImg.enabled = false;

                    // Companion Spirit Pet mini badge beside local player's hero (0 combat bonus)
                    var petGo = new GameObject("PetCompanion");
                    petGo.transform.SetParent(go.transform, false);
                    Stretch(petGo.AddComponent<RectTransform>(), new Vector2(0.62f, 0.18f), new Vector2(1.02f, 0.58f));
                    var petImg = petGo.AddComponent<Image>();
                    petImg.preserveAspect = true;
                    petImg.raycastTarget = false;
                    petImg.enabled = false;

                    // HP bar background & fill
                    var hpBgGo = new GameObject("HpBg");
                    hpBgGo.transform.SetParent(go.transform, false);
                    var hpBgRt = hpBgGo.AddComponent<RectTransform>();
                    Stretch(hpBgRt, new Vector2(0.12f, 0.05f), new Vector2(0.88f, 0.15f));
                    var hpBgImg = hpBgGo.AddComponent<Image>();
                    hpBgImg.color = new Color(0.10f, 0.09f, 0.08f, 0.88f);
                    hpBgImg.raycastTarget = false;

                    var hpFillGo = new GameObject("HpFill");
                    hpFillGo.transform.SetParent(hpBgGo.transform, false);
                    var hpFillRt = hpFillGo.AddComponent<RectTransform>();
                    Stretch(hpFillRt, Vector2.zero, Vector2.one);
                    var hpFillImg = hpFillGo.AddComponent<Image>();
                    hpFillImg.color = new Color(0.18f, 0.82f, 0.45f, 1f);
                    hpFillImg.raycastTarget = false;
                    hpBgGo.SetActive(false);

                    // Stack count + element badge with crisp dark outline for contrast
                    var badgeGo = new GameObject("Badge");
                    badgeGo.transform.SetParent(go.transform, false);
                    var badgeRt = badgeGo.AddComponent<RectTransform>();
                    Stretch(badgeRt, new Vector2(0.04f, 0.14f), new Vector2(0.96f, 0.38f));
                    var badgeTxt = badgeGo.AddComponent<Text>();
                    badgeTxt.font = _font;
                    badgeTxt.fontSize = 15;
                    badgeTxt.fontStyle = FontStyle.Bold;
                    badgeTxt.color = Color.white;
                    badgeTxt.alignment = TextAnchor.LowerCenter;
                    badgeTxt.raycastTarget = false;
                    var badgeOut = badgeGo.AddComponent<Outline>();
                    badgeOut.effectColor = new Color(0.08f, 0.07f, 0.06f, 0.90f);
                    badgeOut.effectDistance = new Vector2(1.2f, -1.2f);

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
                    var expOut = expGo.AddComponent<Outline>();
                    expOut.effectColor = new Color(0.55f, 0.08f, 0.05f, 0.95f);
                    expOut.effectDistance = new Vector2(1.2f, -1.2f);

                    _cells[q, r] = new CellVisual
                    {
                        Q = q,
                        R = r,
                        Root = rt,
                        TileBg = tileBg,
                        FootShadow = shadowImg,
                        PortraitRt = portRt,
                        UnitPortrait = portImg,
                        PetBadge = petImg,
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
                    cell.FootShadow.enabled = false;
                    cell.PetBadge.enabled = false;
                    cell.HpBarBg.SetActive(false);
                    cell.BadgeText.text = "";
                    cell.ExposeTag.text = "";
                    cell.HasAliveUnit = false;
                    cell.IsActiveUnit = false;
                    cell.PortraitRt.localScale = Vector3.one;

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
                        cell.HasAliveUnit = true;
                        cell.IsActiveUnit = !unit.has_acted;
                        cell.FootShadow.enabled = true;
                        cell.UnitPortrait.enabled = true;
                        cell.UnitPortrait.color = unit.has_acted ? new Color(0.68f, 0.68f, 0.68f, 0.92f) : Color.white;
                        string spriteFile = (string.IsNullOrEmpty(unit.sprite_key) ? "hero_spring_caishen" : unit.sprite_key) + ".png";
                        var targetImg = cell.UnitPortrait;
                        _art.LoadSprite(spriteFile, sp => { if (sp != null && targetImg != null) targetImg.sprite = sp; });

                        // Show 0-combat-bonus Companion Pet orbiting local player's main hero stack!
                        if (unit.unit_id == "hero_" + _localPlayerId)
                        {
                            cell.PetBadge.enabled = true;
                            var petImg = cell.PetBadge;
                            _art.LoadSprite(_equippedPetFile, sp => { if (sp != null && petImg != null) petImg.sprite = sp; });
                        }

                        cell.HpBarBg.SetActive(true);
                        float hpRatio = unit.max_hp > 0 ? Mathf.Clamp01((float)unit.hp / unit.max_hp) : 0f;
                        cell.HpBarFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
                        cell.HpBarFill.color = unit.team == 1 ? new Color(0.16f, 0.82f, 0.46f, 1f) : new Color(0.88f, 0.24f, 0.20f, 1f);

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
                    else if (selected != null && selected.owner_id == _localPlayerId && !selected.has_moved && !selected.has_acted && string.IsNullOrEmpty(_pendingSpellId))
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

            if (tappedUnit != null && tappedUnit.alive && tappedUnit.team != selected.team)
            {
                if (selected.has_acted)
                {
                    OnSelectionHintChanged?.Invoke($"【{selected.name}】本回合已行动，请切换其他道兵或点击结束回合");
                    return;
                }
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

            if (selected.has_moved || selected.has_acted)
            {
                OnSelectionHintChanged?.Invoke($"【{selected.name}】本回合已移动或行动完毕");
                return;
            }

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

        private void SpawnFloatingPop(int q, int r, string text, Color col, bool isCrit)
        {
            if (_fxLayer == null || q < 0 || q >= GridW || r < 0 || r >= GridH) return;
            Text pop = _damagePopPool.Count > 0 ? _damagePopPool.Dequeue() : CreatePopText();
            pop.gameObject.SetActive(true);
            pop.text = text;
            pop.color = col;
            pop.fontSize = isCrit ? 32 : 24;
            var cellRt = _cells[q, r].Root;
            pop.rectTransform.anchorMin = cellRt.anchorMin;
            pop.rectTransform.anchorMax = cellRt.anchorMax;
            pop.rectTransform.anchoredPosition = Vector2.zero;
            pop.rectTransform.localScale = isCrit ? new Vector3(1.5f, 1.5f, 1f) : Vector3.one;
            StartCoroutine(AnimatePopRoutine(pop, isCrit));
        }

        private void SpawnHitSparks(int q, int r, int count, Color sparkColor)
        {
            if (_fxLayer == null || _sparkSprite == null || q < 0 || q >= GridW || r < 0 || r >= GridH) return;
            var cellRt = _cells[q, r].Root;
            Vector2 centerAnchor = (cellRt.anchorMin + cellRt.anchorMax) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                var img = _sparkPool.Count > 0 ? _sparkPool.Dequeue() : CreateSparkImage();
                img.gameObject.SetActive(true);
                img.color = sparkColor;
                var rt = img.rectTransform;
                rt.anchorMin = centerAnchor;
                rt.anchorMax = centerAnchor;
                float size = UnityEngine.Random.Range(10f, 20f);
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = Vector2.zero;
                float angle = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                float speed = UnityEngine.Random.Range(48f, 115f);
                Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                StartCoroutine(AnimateSparkRoutine(img, vel));
            }
        }

        private Image CreateSparkImage()
        {
            var go = new GameObject("HitSpark");
            go.transform.SetParent(_fxLayer, false);
            var img = go.AddComponent<Image>();
            img.sprite = _sparkSprite;
            img.raycastTarget = false;
            return img;
        }

        private void SpawnArtVfx(int q, int r, string artFile, float sizePx, float durationSec)
        {
            if (_fxLayer == null || _art == null || q < 0 || q >= GridW || r < 0 || r >= GridH) return;
            _art.LoadSprite(artFile, sp =>
            {
                if (sp == null || _fxLayer == null) return;
                var img = _artVfxPool.Count > 0 ? _artVfxPool.Dequeue() : CreateArtVfxImage();
                img.gameObject.SetActive(true);
                img.sprite = sp;
                img.color = Color.white;
                var cellRt = _cells[q, r].Root;
                var rt = img.rectTransform;
                Vector2 centerAnchor = (cellRt.anchorMin + cellRt.anchorMax) * 0.5f;
                rt.anchorMin = centerAnchor;
                rt.anchorMax = centerAnchor;
                rt.sizeDelta = new Vector2(sizePx, sizePx);
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = Vector3.one * 0.45f;
                StartCoroutine(AnimateArtVfxRoutine(img, durationSec));
            });
        }

        private Image CreateArtVfxImage()
        {
            var go = new GameObject("ArtVfxBurst");
            go.transform.SetParent(_fxLayer, false);
            var img = go.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private IEnumerator AnimateArtVfxRoutine(Image img, float dur)
        {
            float elapsed = 0f;
            var rt = img.rectTransform;
            while (elapsed < dur && img != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float pop = u < 0.25f ? Mathf.Lerp(0.45f, 1.24f, u / 0.25f) : Mathf.Lerp(1.24f, 0.96f, (u - 0.25f) / 0.75f);
                rt.localScale = new Vector3(pop, pop, 1f);
                rt.anchoredPosition = new Vector2(0f, 38f * u);
                img.color = new Color(1f, 1f, 1f, u < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.65f) / 0.35f));
                yield return null;
            }
            if (img != null)
            {
                img.gameObject.SetActive(false);
                _artVfxPool.Enqueue(img);
            }
        }

        private IEnumerator AnimateSparkRoutine(Image img, Vector2 vel)
        {
            float elapsed = 0f;
            const float dur = 0.38f;
            Color c = img.color;
            var rt = img.rectTransform;
            while (elapsed < dur && img != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float ease = 1f - (1f - u) * (1f - u);
                rt.anchoredPosition = vel * ease;
                rt.localScale = Vector3.one * (1f - 0.65f * u);
                img.color = new Color(c.r, c.g, c.b, 1f - u);
                yield return null;
            }
            if (img != null)
            {
                img.gameObject.SetActive(false);
                _sparkPool.Enqueue(img);
            }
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
            var outl = go.AddComponent<Outline>();
            outl.effectColor = new Color(0.18f, 0.04f, 0.02f, 0.95f);
            outl.effectDistance = new Vector2(1.8f, -1.8f);
            return t;
        }

        private IEnumerator AnimatePopRoutine(Text pop, bool isCrit)
        {
            float elapsed = 0f;
            float dur = isCrit ? 0.92f : 0.72f;
            Color startCol = pop.color;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float scale = isCrit ? Mathf.Lerp(1.48f, 1.0f, Mathf.Min(1f, u * 4f)) : Mathf.Lerp(1.18f, 1.0f, Mathf.Min(1f, u * 5f));
                pop.rectTransform.localScale = new Vector3(scale, scale, 1f);
                pop.rectTransform.anchoredPosition = new Vector2(0f, (isCrit ? 68f : 48f) * (1f - (1f - u) * (1f - u)));
                pop.color = new Color(startCol.r, startCol.g, startCol.b, 1f - u * u);
                yield return null;
            }
            pop.gameObject.SetActive(false);
            _damagePopPool.Enqueue(pop);
        }

        // Synthesizes crisp pointy-top hex tile, soft ground shadow, and spark sprites once in memory (0 bytes build bloat).
        private void BuildProceduralBoardSprites()
        {
            const int S = 64;
            var hexTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var pixels = new Color[S * S];
            float r = S * 0.47f;
            float cx = S * 0.5f, cy = S * 0.5f;
            const float sqrt3 = 1.7320508f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - cx);
                    float dy = Mathf.Abs(y + 0.5f - cy);
                    // Pointy-top hexagon SDF
                    float d = Mathf.Max(dx / (r * sqrt3 * 0.5f), (dx * 0.5f + dy * sqrt3 * 0.5f) / (r * sqrt3 * 0.5f));
                    if (d <= 1.0f)
                    {
                        float rim = d > 0.87f ? 1.0f : 0.0f;
                        float edgeAlpha = Mathf.Clamp01((1.0f - d) * 18f);
                        Color col = rim > 0.5f ? new Color(0.62f, 0.48f, 0.24f, 0.95f * edgeAlpha) : new Color(1f, 1f, 1f, 0.74f * edgeAlpha);
                        pixels[y * S + x] = col;
                    }
                    else
                    {
                        pixels[y * S + x] = Color.clear;
                    }
                }
            }
            hexTex.SetPixels(pixels);
            hexTex.Apply();
            _hexTileSprite = Sprite.Create(hexTex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);

            var shTex = new Texture2D(32, 16, TextureFormat.RGBA32, false);
            var shPx = new Color[32 * 16];
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float nx = (x - 15.5f) / 15f;
                    float ny = (y - 7.5f) / 7f;
                    float d2 = nx * nx + ny * ny;
                    float a = d2 < 1f ? Mathf.Pow(1f - d2, 1.6f) : 0f;
                    shPx[y * 32 + x] = new Color(1f, 1f, 1f, a);
                }
            }
            shTex.SetPixels(shPx);
            shTex.Apply();
            _footShadowSprite = Sprite.Create(shTex, new Rect(0, 0, 32, 16), new Vector2(0.5f, 0.5f), 100f);

            var spTex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var spPx = new Color[16 * 16];
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    float nx = (x - 7.5f) / 7.5f;
                    float ny = (y - 7.5f) / 7.5f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = d < 1f ? Mathf.Pow(1f - d, 1.8f) : 0f;
                    spPx[y * 16 + x] = new Color(1f, 1f, 1f, a);
                }
            }
            spTex.SetPixels(spPx);
            spTex.Apply();
            _sparkSprite = Sprite.Create(spTex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 100f);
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
