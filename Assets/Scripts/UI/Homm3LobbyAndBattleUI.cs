using System;
using System.Collections.Generic;
using System.Text;
using Homm3.Audio;
using Homm3.Combat;
using Homm3.Network;
using Homm3.Platform;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Homm3.UI
{
    /// <summary>
    /// Full playable Mobile Multiplayer HOMM3 UI Shell & Screen Stack:
    /// - Lobby (4 Factions, PVE Co-op / 2v2 PvP / Join by Room ID / 6-Char Template Code, Online Room List)
    /// - Interactive Simultaneous Overworld Map (OverworldMapView)
    /// - Interactive 11x7 Hex Tactics Board (HexBoardView) with Spells, Fever, Curio, Altar, Quick-Save & End Turn
    /// - Auto-opening Level-Up Talent Modal (Pick / Banish / Reroll / Skip) & Settlement Modal
    /// - Conscience Store (0 Combat Bonus, 1-Match Trial, 8.5x Gap Bundle), Never-Expiring Travelogue & PVE Slider Workshop
    /// </summary>
    public sealed class Homm3LobbyAndBattleUI : MonoBehaviour
    {
        private static readonly Color ColParchment = new Color(0.96f, 0.94f, 0.87f, 0.96f);
        private static readonly Color ColParchmentTrans = new Color(0.96f, 0.94f, 0.87f, 0.88f);
        private static readonly Color ColJadeDark = new Color(0.11f, 0.36f, 0.27f, 1f);
        private static readonly Color ColJadeMid = new Color(0.16f, 0.48f, 0.36f, 1f);
        private static readonly Color ColGold = new Color(0.80f, 0.60f, 0.20f, 1f);
        private static readonly Color ColCrimson = new Color(0.75f, 0.22f, 0.18f, 1f);
        private static readonly Color ColInk = new Color(0.15f, 0.13f, 0.11f, 1f);
        private static readonly Color ColOverlay = new Color(0.06f, 0.08f, 0.07f, 0.72f);

        private IPlatformService _platform;
        private PlatformHttpClient _http;
        private BattleWebSocketClient _ws;
        private CombatJuiceController _juice;
        private ProceduralSfxPlayer _sfx;
        private ConsoleGamepadNavigator _gamepadNav;
        private RuntimeArtLoader _art;
        private Font _font;

        // Top-level screen containers
        private GameObject _lobbyScreen;
        private GameObject _matchScreen;
        private OverworldMapView _overworldView;
        private HexBoardView _hexBoardView;

        // Modals
        private GameObject _infoModal;
        private Image _infoModalIcon;
        private Text _infoModalTitle;
        private Text _infoModalBody;
        private Button _infoClaimBtn;
        private string _travelogueClaimVolId = "travelogue_vol1_spring";
        private int _travelogueClaimLevel = 1;
        private GameObject _storeModal;
        private Text _storeHeaderText;
        private Text _storeStatusText;
        private InputField _giftRecipientInput;
        private readonly GameObject[] _skuCardRoots = new GameObject[6];
        private readonly Image[] _skuCardImgs = new Image[6];
        private readonly Text[] _skuCardTitles = new Text[6];
        private readonly Button[] _skuCardBuyBtns = new Button[6];
        private readonly Text[] _skuCardBuyLabels = new Text[6];
        private readonly Button[] _skuCardTrialBtns = new Button[6];
        private readonly Button[] _skuCardGiftBtns = new Button[6];
        private SkuDto[] _cachedCatalogItems = Array.Empty<SkuDto>();
        private PlatformPolicyDto _cachedCatalogPolicy;
        private int _storePage;
        private GameObject _pveWorkshopModal;
        private GameObject _townModal;
        private Text _townGoldText;
        private readonly Button[] _townBuildBtns = new Button[4];
        private readonly Text[] _townBuildLabels = new Text[4];
        private GameObject _curioModal;
        private Text _curioGoldText;
        private readonly Button[] _curioBtns = new Button[3];
        private readonly Text[] _curioLabels = new Text[3];
        private GameObject _emotePopup;
        private GameObject _levelUpModal;
        private GameObject _settlementModal;
        private Text _settlementText;
        private Image _settlementFrameImg;
        private Image _settlementPetImg;

        // Lobby widgets
        private Image _lobbyBg;
        private Image _factionPreviewImg;
        private Image _lobbyPetImg;
        private Text _lobbyStatusText;
        private Text _factionDescText;
        private Text _onlineRoomsText;
        private readonly Button[] _roomCardBtns = new Button[4];
        private readonly Text[] _roomCardLabels = new Text[4];
        private readonly string[] _roomCardIds = new string[4];
        private InputField _roomCodeInput;
        private InputField _serverUrlInput;

        // PVE Workshop sliders & toggles
        private InputField _pveNameInput;
        private Slider _hpSlider;
        private Slider _spdSlider;
        private Slider _spawnSlider;
        private Slider _feintSlider;
        private Text _pveSliderLabel;
        private Text _pveLlmToggleLbl;
        private Text _pveEasterToggleLbl;
        private string _pvePersonality = "feinter";
        private bool _pveEnableLlm = true;
        private bool _pveEnableEaster = true;

        // Match HUD widgets
        private Text _matchTopHudText;
        private Text _matchHintText;
        private Text _bossBarkText;
        private GameObject _unitInspectorStrip;
        private Text _unitInspectorText;
        private Text _endTurnBtnLabel;
        private Text _muteBtnLabel;
        private Text _shakeBtnLabel;
        private Text _flashBtnLabel;
        private Text _levelUpPromptText;
        private readonly Button[] _talentPickBtns = new Button[3];
        private readonly Text[] _talentPickLabels = new Text[3];
        private readonly Button[] _talentBanishBtns = new Button[3];

        // State
        private string _selectedFaction = "qingyun";
        private string _activeRoomId = "";
        private string _activeBattleTicket = "";
        private string _lastTemplateCode = "";
        private string _localPlayerId = "";
        private string _equippedPetArt = "pet_jade_rabbit_default.png";
        private string _equippedLobbyBg = "bg_overworld_spring_map.jpg";
        private readonly HashSet<string> _ownedSkus = new HashSet<string>();
        private string _lastPhase = "";
        private RoomSnapshotDto _lastSnap;
        private bool _showingOverworld;
        private float _turnTickAccum;

        private void Awake()
        {
            _platform = PlatformServiceFactory.Create();
            _http = gameObject.AddComponent<PlatformHttpClient>();
            _ws = gameObject.AddComponent<BattleWebSocketClient>();
            _juice = gameObject.AddComponent<CombatJuiceController>();
            _sfx = gameObject.AddComponent<ProceduralSfxPlayer>();
            _gamepadNav = gameObject.AddComponent<ConsoleGamepadNavigator>();
            _art = gameObject.AddComponent<RuntimeArtLoader>();
            _font = Resources.Load<Font>("Fonts/Homm3CJK");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            EnsureEventSystem();
            BuildFullUI();
        }

        private void Update()
        {
            if (_lastSnap == null || _lastSnap.phase == "settled" || _endTurnBtnLabel == null) return;
            _turnTickAccum += Time.unscaledDeltaTime;
            if (_turnTickAccum < 0.5f) return;
            _turnTickAccum = 0f;
            UpdateEndTurnLabel(_lastSnap);
        }

        private void OnEnable()
        {
            _ws.OnEnvelopeReceived += HandleBattleEnvelope;
            _ws.OnError += err => HudEventBus.EmitStatus("联机提示: " + err);
            HudEventBus.OnStatusChanged += HandleBusStatus;
            HudEventBus.OnBossBarkChanged += HandleBusBossBark;
        }

        private void OnDisable()
        {
            _ws.OnEnvelopeReceived -= HandleBattleEnvelope;
            HudEventBus.OnStatusChanged -= HandleBusStatus;
            HudEventBus.OnBossBarkChanged -= HandleBusBossBark;
        }

        private void HandleBusStatus(string msg)
        {
            if (_lobbyStatusText != null) _lobbyStatusText.text = msg;
        }

        private void HandleBusBossBark(string bark)
        {
            if (_bossBarkText != null) _bossBarkText.text = bark;
            if (_sfx != null) _sfx.DuckBgmBriefly(1.1f);
        }

        private void Start()
        {
            ShowLobbyScreen();
            SelectFaction("qingyun");
            SignInPlatform();
        }

        private void SignInPlatform()
        {
            ApplyServerUrlFromInput();
            _platform.SignIn(auth =>
            {
                if (!auth.Ok) { SetStatus("登录已取消"); return; }
                _http.Login(new LoginRequestDto
                {
                    channel = auth.Channel,
                    platform = auth.Platform,
                    code = auth.AuthCode,
                    display_name = auth.DisplayName
                }, (resp, err) =>
                {
                    if (err != null || resp == null || !resp.ok)
                    {
                        SetStatus("未连上平台服（可修改顶部服务器地址后重试，或先启动 homm3-platform）: " + err);
                        return;
                    }
                    _localPlayerId = resp.player_id;
                    SyncOwnedCompanionPet(resp.owned_skus);
                    SetStatus($"欢迎 {resp.display_name} [{resp.platform}] · 默认玉兔灵宠已到账 · 零数值良心服");
                    RefreshOnlineRooms();
                });
            });
        }

        private void SyncOwnedCompanionPet(string[] ownedSkus)
        {
            _ownedSkus.Clear();
            if (ownedSkus != null)
            {
                for (int i = 0; i < ownedSkus.Length; i++)
                {
                    if (!string.IsNullOrEmpty(ownedSkus[i]))
                        _ownedSkus.Add(ownedSkus[i]);
                }
            }
            ApplyCosmeticVisuals(null);
        }

        private void ApplyCosmeticVisuals(string trialSkuId)
        {
            string pet = "pet_jade_rabbit_default.png";
            if (_ownedSkus.Contains("pet_pixiu_lucky")) pet = "pet_pixiu_lucky.png";
            else if (_ownedSkus.Contains("pet_golden_toad_spring")) pet = "pet_golden_toad_spring.png";
            if (trialSkuId == "pet_pixiu_lucky") pet = "pet_pixiu_lucky.png";
            else if (trialSkuId == "pet_golden_toad_spring") pet = "pet_golden_toad_spring.png";

            _equippedPetArt = pet;
            if (_hexBoardView != null) _hexBoardView.SetEquippedPetFile(_equippedPetArt);
            if (_lobbyPetImg != null)
                _art.LoadSprite(_equippedPetArt, sp => { if (sp != null && _lobbyPetImg != null) _lobbyPetImg.sprite = sp; });
            if (_settlementPetImg != null)
                _art.LoadSprite(_equippedPetArt, sp => { if (sp != null && _settlementPetImg != null) _settlementPetImg.sprite = sp; });

            string lobbyBg = (_ownedSkus.Contains("room_theme_spring_pavilion") || trialSkuId == "room_theme_spring_pavilion")
                ? "bg_spring_pavilion.jpg"
                : "bg_overworld_spring_map.jpg";
            if (lobbyBg != _equippedLobbyBg || (_lobbyBg != null && _lobbyBg.sprite == null))
            {
                _equippedLobbyBg = lobbyBg;
                if (_lobbyBg != null)
                    _art.LoadSprite(_equippedLobbyBg, sp => { if (sp != null && _lobbyBg != null) _lobbyBg.sprite = sp; });
            }
        }

        private static string DetectDefaultPlatformUrl()
        {
            try
            {
                if (!string.IsNullOrEmpty(Application.absoluteURL) && Application.absoluteURL.StartsWith("http"))
                {
                    var uri = new Uri(Application.absoluteURL);
                    string scheme = uri.Scheme;
                    if (uri.Port == 28088)
                        return $"{scheme}://{uri.Host}:28080";
                    if (uri.Port == 18088 || uri.Port == 8088)
                        return $"{scheme}://{uri.Host}:18080";
                    if (uri.Port == 80 || uri.Port == 443)
                        return $"{scheme}://{uri.Host}";
                }
            }
            catch { }
            return "http://127.0.0.1:28080";
        }

        private void ApplyServerUrlFromInput()
        {
            if (_serverUrlInput == null || string.IsNullOrWhiteSpace(_serverUrlInput.text)) return;
            string pUrl = _serverUrlInput.text.Trim().TrimEnd('/');
            string bUrl = pUrl;
            if (pUrl.Contains(":28080")) bUrl = pUrl.Replace(":28080", ":28090");
            else if (pUrl.Contains(":18080")) bUrl = pUrl.Replace(":18080", ":18090");
            else if (pUrl.Contains(":8080")) bUrl = pUrl.Replace(":8080", ":8090");
            _http.SetBaseUrls(pUrl, bUrl);
        }

        private void SelectFaction(string faction)
        {
            _selectedFaction = faction;
            string spriteFile = "hero_spring_caishen.png";
            string desc = "【青云剑宗 · 金/木】太乙剑仙高机动切后排 + 竹林飞剑道童 + 金蟾福卫";
            if (faction == "danxia")
            {
                spriteFile = "unit_danxia_phoenix.png";
                desc = "【丹霞道宫 · 火/木】朱雀离火凤远程爆发 + 火羽弩手 + 丹炉护法力士";
            }
            else if (faction == "penglai")
            {
                spriteFile = "unit_penglai_archer.png";
                desc = "【蓬莱灵屿 · 水/金】沧溟仙君 + 蓬莱仙鹤弓手 + 寒玉玄冰卫（水雷连携）";
            }
            else if (faction == "kunlun")
            {
                spriteFile = "unit_kunlun_qilin.png";
                desc = "【昆仑福地 · 土/火】麒麟招财尊高血高暴 + 爆竹投石手 + 三足金蟾重卫";
            }
            if (_factionDescText != null) _factionDescText.text = desc;
            _art.LoadSprite(spriteFile, sp => { if (sp != null && _factionPreviewImg != null) _factionPreviewImg.sprite = sp; });

            if (!string.IsNullOrEmpty(_activeRoomId))
            {
                SendBattleAction(new BattleActionDto { type = "select_faction", faction = faction });
            }
        }

        private void RefreshOnlineRooms()
        {
            ApplyServerUrlFromInput();
            _http.ListActiveBattleRooms((res, err) =>
            {
                for (int i = 0; i < _roomCardBtns.Length; i++)
                {
                    _roomCardIds[i] = "";
                    if (_roomCardBtns[i] != null) _roomCardBtns[i].gameObject.SetActive(false);
                }
                if (_onlineRoomsText == null) return;
                if (err != null || res == null || res.rooms == null || res.rooms.Length == 0)
                {
                    _onlineRoomsText.text = "当前暂无活跃房间：点击【一键快速开黑】或【创建房间】立即开局！";
                    return;
                }
                _onlineRoomsText.text = $"发现 {res.rooms.Length} 个在线房间（点击下方卡片直接加入）：";
                int shown = 0;
                for (int i = 0; i < res.rooms.Length && shown < _roomCardBtns.Length; i++)
                {
                    var rm = res.rooms[i];
                    if (rm.phase == "settled") continue;
                    _roomCardIds[shown] = rm.room_id;
                    if (_roomCardBtns[shown] != null) _roomCardBtns[shown].gameObject.SetActive(true);
                    if (_roomCardLabels[shown] != null)
                        _roomCardLabels[shown].text = $"加入 {rm.room_id} | {rm.mode} | {Mathf.Max(1, rm.player_count)}人 | 第{rm.round}回合{(string.IsNullOrEmpty(rm.template_code) ? "" : " · 码:" + rm.template_code)}";
                    shown++;
                }
                if (shown == 0)
                    _onlineRoomsText.text = "现有房间已结束：点击【一键快速开黑】立即开启新战局！";
            });
        }

        private void OnClickQuickMatch(string mode)
        {
            ApplyServerUrlFromInput();
            if (string.IsNullOrEmpty(_http.SessionToken)) { SignInPlatform(); return; }
            _sfx.Play(SfxKind.Tap);
            _http.ListActiveBattleRooms((res, err) =>
            {
                if (err == null && res != null && res.rooms != null)
                {
                    for (int i = 0; i < res.rooms.Length; i++)
                    {
                        var rm = res.rooms[i];
                        if (rm.phase != "settled" && rm.mode == mode && rm.player_count < 4)
                        {
                            JoinRoomById(rm.room_id);
                            return;
                        }
                    }
                }
                OnClickCreateMatch(mode);
            });
        }

        private void JoinRoomById(string roomId)
        {
            if (string.IsNullOrEmpty(roomId)) return;
            ApplyServerUrlFromInput();
            if (string.IsNullOrEmpty(_http.SessionToken)) { SignInPlatform(); return; }
            _sfx.Play(SfxKind.Tap);
            _http.JoinRoom(roomId, (res, err) =>
            {
                if (err != null || res == null || !res.ok)
                {
                    SetStatus("加入房间失败: " + err);
                    return;
                }
                EnterOnlineRoom(res);
            });
        }

        private void OnClickCreateMatch(string mode)
        {
            ApplyServerUrlFromInput();
            if (string.IsNullOrEmpty(_http.SessionToken)) { SignInPlatform(); return; }
            string code = _roomCodeInput != null ? _roomCodeInput.text.Trim().ToUpperInvariant() : "";
            string tplCode = (code.Length == 6) ? code : _lastTemplateCode;

            _http.CreateRoom(mode, tplCode, (res, err) =>
            {
                if (err != null || res == null || !res.ok)
                {
                    SetStatus("建房失败: " + err);
                    return;
                }
                EnterOnlineRoom(res);
            });
        }

        private void OnClickJoinMatchByInput()
        {
            ApplyServerUrlFromInput();
            if (string.IsNullOrEmpty(_http.SessionToken)) { SignInPlatform(); return; }
            string roomId = _roomCodeInput != null ? _roomCodeInput.text.Trim() : "";
            if (string.IsNullOrEmpty(roomId))
            {
                SetStatus("请在输入框填写房间号（如 room_xxxx）再点击加入");
                return;
            }
            _http.JoinRoom(roomId, (res, err) =>
            {
                if (err != null || res == null || !res.ok)
                {
                    SetStatus("加入房间失败: " + err);
                    return;
                }
                EnterOnlineRoom(res);
            });
        }

        private void EnterOnlineRoom(CreateRoomResponseDto res)
        {
            _activeRoomId = res.room.room_id;
            _activeBattleTicket = res.battle_ticket;
            _platform.InviteFriendToRoom(_activeRoomId, res.room.template_code);
            ShowMatchScreen(false);
            SetMatchHint($"已连接房间 [{_activeRoomId}]（已复制邀请码），正在同步六边形战棋...");
            string wsUrl = RewriteWsUrlForConfiguredHost(res.battle_ws_url);
            _ws.Connect(wsUrl, res.battle_ticket);
        }

        // Ensures mobile/LAN players never try to dial 127.0.0.1 when platform runs on a LAN IP.
        private string RewriteWsUrlForConfiguredHost(string rawWsUrl)
        {
            if (string.IsNullOrEmpty(rawWsUrl) || _http == null || string.IsNullOrEmpty(_http.BaseUrl)) return rawWsUrl;
            try
            {
                var wsUri = new Uri(rawWsUrl);
                var httpUri = new Uri(_http.BaseUrl);
                if ((wsUri.Host == "127.0.0.1" || wsUri.Host == "localhost") && httpUri.Host != "127.0.0.1" && httpUri.Host != "localhost")
                {
                    var builder = new UriBuilder(wsUri) { Host = httpUri.Host };
                    if (httpUri.Scheme == "https") builder.Scheme = "wss";
                    return builder.Uri.ToString();
                }
            }
            catch { }
            return rawWsUrl;
        }

        private void SendBattleAction(BattleActionDto action)
        {
            _ws.SendAction(action);
        }

        private void HandleBattleEnvelope(BattleMessageEnvelopeDto env)
        {
            if (env == null) return;
            if (env.type == "error" && !string.IsNullOrEmpty(env.message))
            {
                SetMatchHint("操作提示: " + env.message);
                return;
            }
            if (env.directive != null && !string.IsNullOrEmpty(env.directive.boss_bark))
            {
                HudEventBus.EmitBossBark($"慢脑军师({env.directive.source}): 「{env.directive.boss_bark}」");
            }
            if (env.type == "welcome" && !string.IsNullOrEmpty(_selectedFaction) && _selectedFaction != "qingyun")
            {
                SendBattleAction(new BattleActionDto { type = "select_faction", faction = _selectedFaction });
            }
            if (env.snapshot != null && !string.IsNullOrEmpty(env.snapshot.room_id))
            {
                _lastSnap = env.snapshot;
                if (!string.IsNullOrEmpty(env.player_id)) _localPlayerId = env.player_id;
                RefreshMatchUI();
            }
        }

        private void RefreshMatchUI()
        {
            if (_lastSnap == null) return;
            var sn = _lastSnap;
            var myHero = FindMyHero(sn);
            int mana = myHero != null ? myHero.mana : 0;
            int maxMana = myHero != null ? myHero.max_mana : 80;
            int lv = myHero != null ? myHero.hero_level : 1;

            if (_matchTopHudText != null)
            {
                string feverStr = sn.fever_rounds_left > 0 ? $"狂潮({sn.fever_rounds_left}回!)" : $"狂潮{sn.fever_streak}/5";
                string stageStr = sn.encounter_stage == 1 ? "妖卫营先锋" : "年兽决战";
                string rid = (!string.IsNullOrEmpty(sn.room_id) && sn.room_id.Length > 10)
                    ? sn.room_id.Substring(sn.room_id.Length - 6)
                    : sn.room_id;
                _matchTopHudText.text = $"房:{rid}({Mathf.Max(1, sn.player_count)}人) | Lv.{lv} | R{sn.round} | 金{sn.match_gold}(+{sn.gold_per_round}) | 蓝{mana}/{maxMana} | {feverStr} | {stageStr}";
                HudEventBus.EmitBattleHud(sn.round, sn.match_gold, sn.fever_streak);
            }
            if (!string.IsNullOrEmpty(sn.last_emote) && _bossBarkText != null && sn.recent_events != null && sn.recent_events.Length > 0 && sn.recent_events[sn.recent_events.Length - 1].type == "emote")
            {
                _bossBarkText.text = "【队友信号】" + sn.last_emote;
            }
            else if (sn.macro_directive != null && !string.IsNullOrEmpty(sn.macro_directive.boss_bark) && _bossBarkText != null)
            {
                _bossBarkText.text = $"慢脑军师({sn.macro_directive.source}): 「{sn.macro_directive.boss_bark}」";
            }
            if (sn.recent_events != null && sn.recent_events.Length > 0)
            {
                var lastEv = sn.recent_events[sn.recent_events.Length - 1];
                SetMatchHint(lastEv.detail);
            }

            // Auto-switch view when server transitions phase (e.g. Camp Cleared -> Overworld Sync)
            if (sn.phase != _lastPhase)
            {
                _lastPhase = sn.phase;
                if (sn.phase == "overworld_sync") ToggleOverworldHex(true);
            }

            UpdateEndTurnLabel(sn);
            RefreshTownAndCurioModals(sn);

            _overworldView.ApplySnapshot(sn);
            _hexBoardView.ApplySnapshot(sn, _localPlayerId);

            // Auto-open Level-Up Talent Modal (Pick / Banish / Reroll / Skip)
            bool showLvUp = myHero != null && myHero.pending_level_up && sn.phase != "settled";
            if (_levelUpModal != null)
            {
                _levelUpModal.SetActive(showLvUp);
                if (showLvUp && sn.level_choices != null)
                {
                    _levelUpPromptText.text = $"道行精进 Lv.{myHero.hero_level}！三选一道法天赋（剩余重随 {sn.rerolls_left} · 已封印 {(sn.banished_skills != null ? sn.banished_skills.Length : 0)}/2）";
                    for (int i = 0; i < 3; i++)
                    {
                        bool has = i < sn.level_choices.Length;
                        _talentPickBtns[i].gameObject.SetActive(has);
                        _talentBanishBtns[i].gameObject.SetActive(has);
                        if (has)
                        {
                            var ch = sn.level_choices[i];
                            _talentPickLabels[i].text = $"{ch.name}\n{ch.desc}";
                        }
                    }
                }
            }

            // Auto-open Settlement Modal when match finishes
            if (sn.phase == "settled" && _settlementModal != null && !_settlementModal.activeSelf)
            {
                _settlementModal.SetActive(true);
                string outcome = sn.winner_team == 1 ? "【仙宗联军大捷！】" : "【战局已定 · 胜败乃兵家常事】";
                _settlementText.text = $"{outcome}\n回合数: {sn.round} | 狂潮触发: {sn.fever_triggers} 次 | 结算金元宝: {sn.match_gold}\n\n• 永不过期【游历手记】经验 +150 已同步平台服\n• 若本局开启了【1局免费试穿】，结算回调已自动无痛回收";
            }
        }

        private OverworldHeroDto FindMyHero(RoomSnapshotDto sn)
        {
            if (sn == null || sn.overworld_heroes == null) return null;
            for (int i = 0; i < sn.overworld_heroes.Length; i++)
                if (sn.overworld_heroes[i].player_id == _localPlayerId) return sn.overworld_heroes[i];
            return sn.overworld_heroes.Length > 0 ? sn.overworld_heroes[0] : null;
        }

        private void UpdateEndTurnLabel(RoomSnapshotDto sn)
        {
            if (_endTurnBtnLabel == null || sn == null) return;
            int total = Mathf.Max(1, sn.player_count);
            int ready = sn.ready_players != null ? sn.ready_players.Length : 0;
            int secLeft = 0;
            if (sn.turn_deadline_ms > 0)
            {
                long remMs = sn.turn_deadline_ms - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                secLeft = Mathf.Clamp((int)(remMs / 1000L), 0, 99);
            }
            _endTurnBtnLabel.text = total > 1
                ? $"结束回合({ready}/{total}·{secLeft}s)"
                : "结束回合(AI行动)";
        }

        private void RefreshTownAndCurioModals(RoomSnapshotDto sn)
        {
            if (sn == null) return;
            if (_townGoldText != null)
                _townGoldText.text = $"仙山主城建设与募兵 | 当前金元宝: {sn.match_gold}（每回合 +{sn.gold_per_round}）";
            if (sn.town_buildings != null)
            {
                for (int i = 0; i < _townBuildBtns.Length && i < sn.town_buildings.Length; i++)
                {
                    var b = sn.town_buildings[i];
                    if (_townBuildLabels[i] != null)
                        _townBuildLabels[i].text = b.built ? $"【已建✓】{b.name}\n{b.effect}" : $"{b.name} ({b.cost}金)\n{b.effect}";
                    if (_townBuildBtns[i] != null)
                        _townBuildBtns[i].interactable = !b.built && sn.match_gold >= b.cost;
                }
            }
            if (_curioGoldText != null)
                _curioGoldText.text = $"新春奇货摊（零战力外带 · 仅当局生效）| 当前金元宝: {sn.match_gold}";
            if (sn.curio_shop != null)
            {
                for (int i = 0; i < _curioBtns.Length && i < sn.curio_shop.Length; i++)
                {
                    var c = sn.curio_shop[i];
                    if (_curioLabels[i] != null)
                        _curioLabels[i].text = $"{c.name}\n费用: {c.cost} 金元宝";
                    if (_curioBtns[i] != null)
                        _curioBtns[i].interactable = sn.match_gold >= c.cost;
                }
            }
        }

        private void UpdateUnitInspector(HexUnitDto u)
        {
            if (_unitInspectorText == null) return;
            if (u == null)
            {
                _unitInspectorText.text = "点击任意六边形己方兵堆：绿格移动 · 红格攻击 · 破绽反击 +35% 暴击";
                return;
            }
            string st = u.defending ? "防御+35%" : (u.waiting ? "蓄势+10%暴" : (u.has_acted ? "已行动" : "可行动"));
            _unitInspectorText.text = $"选中【{u.name}】x{Mathf.Max(1, u.stack_count)} | 血 {u.hp}/{u.max_hp} | 攻 {u.attack} 防 {u.defense} 暴 {(int)(u.crit_rate * 100)}% | 移 {u.move_range} 射 {u.attack_range} | {st}";
        }

        private void ShowLobbyScreen()
        {
            _lobbyScreen.SetActive(true);
            _matchScreen.SetActive(false);
            _infoModal.SetActive(false);
            if (_storeModal != null) _storeModal.SetActive(false);
            _pveWorkshopModal.SetActive(false);
            if (_townModal != null) _townModal.SetActive(false);
            if (_curioModal != null) _curioModal.SetActive(false);
            if (_emotePopup != null) _emotePopup.SetActive(false);
            _levelUpModal.SetActive(false);
            _settlementModal.SetActive(false);
        }

        private void ShowMatchScreen(bool overworldFirst)
        {
            _showingOverworld = overworldFirst;
            _lobbyScreen.SetActive(false);
            _matchScreen.SetActive(true);
            _overworldView.gameObject.SetActive(_showingOverworld);
            _hexBoardView.gameObject.SetActive(!_showingOverworld);
            if (_unitInspectorStrip != null) _unitInspectorStrip.SetActive(!_showingOverworld);
            _levelUpModal.SetActive(false);
            _settlementModal.SetActive(false);
        }

        private void ToggleOverworldHex(bool showOverworld)
        {
            _showingOverworld = showOverworld;
            _overworldView.gameObject.SetActive(showOverworld);
            _hexBoardView.gameObject.SetActive(!showOverworld);
            if (_unitInspectorStrip != null) _unitInspectorStrip.SetActive(!showOverworld);
        }

        private void OpenStoreModal()
        {
            if (_storeModal == null) return;
            _storeModal.SetActive(true);
            _storePage = 0;
            if (_storeStatusText != null) _storeStatusText.text = "正在拉取平台服良心商城清单...";
            _http.FetchCatalog(_platform.PlatformId, (cat, err) =>
            {
                if (err != null || cat == null)
                {
                    if (_storeStatusText != null) _storeStatusText.text = "拉取失败: " + err;
                    return;
                }
                _cachedCatalogItems = cat.items ?? Array.Empty<SkuDto>();
                _cachedCatalogPolicy = cat.policy;
                if (_storeHeaderText != null)
                {
                    bool hideIap = cat.policy != null && cat.policy.hide_real_money_iap;
                    _storeHeaderText.text = hideIap
                        ? "良心外观坊【国内无版号小游戏模式：已物理隐藏真钱内购与赠礼】"
                        : $"良心外观坊（硬约束 战力+0 · 零抽卡 · 共 {_cachedCatalogItems.Length} 款纯外观/灵宠/礼盒）";
                }
                if (_giftRecipientInput != null)
                    _giftRecipientInput.gameObject.SetActive(cat.policy == null || !cat.policy.hide_friend_gifting);
                if (_storeStatusText != null)
                    _storeStatusText.text = "支持 1 局免费试穿（结算自动回收）、Steam 式 8.5 折缺口礼盒、好友纯外观赠礼";
                RenderStorePage();
            });
        }

        private void RenderStorePage()
        {
            int total = _cachedCatalogItems != null ? _cachedCatalogItems.Length : 0;
            int maxPage = Mathf.Max(0, (total - 1) / 6);
            _storePage = Mathf.Clamp(_storePage, 0, maxPage);
            bool hideIap = _cachedCatalogPolicy != null && _cachedCatalogPolicy.hide_real_money_iap;
            bool hideGift = _cachedCatalogPolicy != null && _cachedCatalogPolicy.hide_friend_gifting;

            for (int i = 0; i < 6; i++)
            {
                int idx = _storePage * 6 + i;
                bool active = idx < total;
                if (_skuCardRoots[i] != null) _skuCardRoots[i].SetActive(active);
                if (!active) continue;

                var sku = _cachedCatalogItems[idx];
                string priceTxt = sku.tier == "bundle" ? "8.5折动态报价" : (sku.price_fen == 0 ? "全员免费" : $"¥{sku.price_fen / 100f:0.##}");
                if (_skuCardTitles[i] != null)
                    _skuCardTitles[i].text = $"{sku.name}\n{priceTxt} · 战力+{sku.combat_bonus}";

                var imgTarget = _skuCardImgs[i];
                if (imgTarget != null)
                {
                    string file = RuntimeArtLoader.FileNameFromAssetPath(sku.art_asset);
                    _art.LoadSprite(file, sp => { if (sp != null && imgTarget != null) imgTarget.sprite = sp; });
                }

                if (_skuCardBuyBtns[i] != null)
                {
                    bool showBuy = !hideIap && (sku.price_fen > 0 || sku.tier == "bundle");
                    _skuCardBuyBtns[i].gameObject.SetActive(showBuy);
                    if (_skuCardBuyLabels[i] != null)
                        _skuCardBuyLabels[i].text = sku.tier == "bundle" ? "8.5折补齐" : "购买";
                }
                if (_skuCardTrialBtns[i] != null)
                    _skuCardTrialBtns[i].gameObject.SetActive(sku.supports_trial);
                if (_skuCardGiftBtns[i] != null)
                    _skuCardGiftBtns[i].gameObject.SetActive(!hideIap && !hideGift && sku.giftable);
            }
        }

        private void OnClickStoreCardBuy(int slot)
        {
            int idx = _storePage * 6 + slot;
            if (_cachedCatalogItems == null || idx >= _cachedCatalogItems.Length) return;
            var sku = _cachedCatalogItems[idx];
            if (sku.tier == "bundle")
            {
                _http.QuoteGapBundle(sku.id, (qRes, err) =>
                {
                    if (err != null || qRes == null || !qRes.ok) { SetStoreStatus("缺口礼盒报价失败: " + err); return; }
                    SetStoreStatus($"缺口报价：补买 {qRes.quote.missing_items.Length} 件，8.5 折 ¥{qRes.quote.discounted_fen / 100f:0.00}，正在下单...");
                    CompleteChannelOrder(sku.id, qRes.quote);
                });
                return;
            }
            CompleteChannelOrder(sku.id, null);
        }

        private void CompleteChannelOrder(string skuId, BundleQuoteDto quote)
        {
            _http.CreateOrder(skuId, quote, (ordRes, err) =>
            {
                if (err != null || ordRes == null || !ordRes.ok) { SetStoreStatus("下单失败: " + err); return; }
                _platform.RequestPurchase(skuId, ordRes.order.order_id, ordRes.order.amount_fen, (paid, txId) =>
                {
                    if (!paid) { SetStoreStatus("支付已取消: " + txId); return; }
                    _http.FulfillSandboxOrder(ordRes.order, txId, (ok, msg) =>
                    {
                        if (!ok) { SetStoreStatus("验单失败: " + msg); return; }
                        _sfx.Play(SfxKind.Coin);
                        SetStoreStatus($"已到账【{skuId}】（战力+0 良心纯外观）！");
                        _ownedSkus.Add(skuId);
                        if (skuId == "bundle_spring_fortune_set")
                        {
                            _ownedSkus.Add("skin_hero_spring_caishen");
                            _ownedSkus.Add("pet_golden_toad_spring");
                            _ownedSkus.Add("ice_ingot_drop_skin");
                            _ownedSkus.Add("ice_calligraphy_crit");
                        }
                        ApplyCosmeticVisuals(null);
                    });
                });
            });
        }

        private void OnClickStoreCardTrial(int slot)
        {
            int idx = _storePage * 6 + slot;
            if (_cachedCatalogItems == null || idx >= _cachedCatalogItems.Length) return;
            var sku = _cachedCatalogItems[idx];
            _http.StartFreeTrial(sku.id, (ok, msg) =>
            {
                SetStoreStatus(ok ? $"已装备【{sku.name}】1 局免费试穿（结算自动回收）" : "试穿提示: " + msg);
                if (ok)
                {
                    _sfx.Play(SfxKind.Tap);
                    ApplyCosmeticVisuals(sku.id);
                }
            });
        }

        private void OnClickStoreCardGift(int slot)
        {
            int idx = _storePage * 6 + slot;
            if (_cachedCatalogItems == null || idx >= _cachedCatalogItems.Length) return;
            var sku = _cachedCatalogItems[idx];
            string recip = _giftRecipientInput != null ? _giftRecipientInput.text.Trim() : "";
            if (string.IsNullOrEmpty(recip)) { SetStoreStatus("请先在右上角输入受赠好友 PlayerID（支持黑卡退款位图精准回收）"); return; }
            _http.SendFriendGift(sku.id, recip, (ordRes, err) =>
            {
                if (err != null || ordRes == null || !ordRes.ok) { SetStoreStatus("赠礼下单失败: " + err); return; }
                _http.FulfillSandboxOrder(ordRes.order, "gift_tx_" + ordRes.order.order_id, (ok, msg) =>
                {
                    SetStoreStatus(ok ? $"已赠礼【{sku.name}】给好友 {recip}！" : "赠礼验单失败: " + msg);
                    if (ok) _sfx.Play(SfxKind.Coin);
                });
            });
        }

        private void SetStoreStatus(string msg)
        {
            if (_storeStatusText != null) _storeStatusText.text = msg;
            SetStatus(msg);
        }

        private void OpenTravelogueModal()
        {
            _infoModal.SetActive(true);
            _infoModalTitle.text = "游历手记书架（永不过期 · 绝不清零逼肝）";
            _infoModalBody.text = "正在读取游历进度...";
            if (_infoClaimBtn != null) _infoClaimBtn.gameObject.SetActive(false);
            _http.FetchTravelogue((res, err) =>
            {
                if (err != null || res == null || res.volumes == null) { _infoModalBody.text = "读取失败: " + err; return; }
                var sb = new StringBuilder();
                for (int i = 0; i < res.volumes.Length; i++)
                {
                    var v = res.volumes[i];
                    int claimed = v.claimed_levels != null ? v.claimed_levels.Length : 0;
                    sb.AppendLine($"• {v.volume_id} | Lv.{v.level} (XP {v.xp}) | 永不过期:{v.never_expires} | 已领:{claimed} 档");
                    if (i == 0 && v.level > claimed)
                    {
                        _travelogueClaimVolId = v.volume_id;
                        _travelogueClaimLevel = claimed + 1;
                        if (_infoClaimBtn != null) _infoClaimBtn.gameObject.SetActive(true);
                    }
                }
                _infoModalBody.text = sb.ToString();
            });
        }

        private void OnClickCreateCustomTemplateFromWorkshop()
        {
            string tplName = _pveNameInput != null && !string.IsNullOrWhiteSpace(_pveNameInput.text) ? _pveNameInput.text.Trim() : "手游自定义双脑局";
            var req = new PveTemplateCreateDto
            {
                name = tplName,
                personality = _pvePersonality,
                hp_mult = _hpSlider != null ? _hpSlider.value : 1.3f,
                speed_mult = _spdSlider != null ? _spdSlider.value : 1.1f,
                spawn_rate_mult = _spawnSlider != null ? _spawnSlider.value : 1.2f,
                feint_freq = _feintSlider != null ? _feintSlider.value : 0.7f,
                enable_llm = _pveEnableLlm,
                enable_easter = _pveEnableEaster
            };
            _http.CreatePveTemplate(req, (res, err) =>
            {
                if (err != null || res == null || !res.ok)
                {
                    SetStatus("创建模板失败: " + err);
                    return;
                }
                _lastTemplateCode = res.template.code;
                if (_roomCodeInput != null) _roomCodeInput.text = _lastTemplateCode;
                _pveWorkshopModal.SetActive(false);
                SetStatus($"已生成 6 位 PVE 分享码 [{_lastTemplateCode}]（防刷收益封顶 {res.template.reward_cap_mult:0.##}x），一键开房开黑！");
            });
        }

        private void SetStatus(string msg)
        {
            HudEventBus.EmitStatus(msg);
        }

        private void SetMatchHint(string msg)
        {
            if (_matchHintText != null) _matchHintText.text = msg;
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }

        private void BuildFullUI()
        {
            var canvasGo = new GameObject("Homm3MobileCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            Stretch(safeGo.AddComponent<RectTransform>(), Vector2.zero, Vector2.one);
            safeGo.AddComponent<SafeAreaFitter>();

            BuildLobbyScreen(safeGo.transform);
            BuildMatchScreen(safeGo.transform);
            BuildInfoModal(safeGo.transform);
            BuildStoreModal(safeGo.transform);
            BuildPveWorkshopModal(safeGo.transform);
            BuildTownModal(safeGo.transform);
            BuildCurioModal(safeGo.transform);
            BuildEmotePopup(safeGo.transform);
            BuildLevelUpModal(safeGo.transform);
            BuildSettlementModal(safeGo.transform);
        }

        private void BuildLobbyScreen(Transform parent)
        {
            _lobbyScreen = new GameObject("LobbyScreen");
            _lobbyScreen.transform.SetParent(parent, false);
            Stretch(_lobbyScreen.AddComponent<RectTransform>(), Vector2.zero, Vector2.one);

            var bgGo = new GameObject("LobbyBg");
            bgGo.transform.SetParent(_lobbyScreen.transform, false);
            Stretch(bgGo.AddComponent<RectTransform>(), Vector2.zero, Vector2.one);
            _lobbyBg = bgGo.AddComponent<Image>();
            _lobbyBg.color = Color.white;
            _lobbyBg.raycastTarget = false;
            _art.LoadSprite("bg_overworld_spring_map.jpg", sp => { if (sp != null && _lobbyBg != null) _lobbyBg.sprite = sp; });

            var card = CreatePanel("LobbyCard", _lobbyScreen.transform, ColParchmentTrans);
            Stretch(card.GetComponent<RectTransform>(), new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f));

            var title = CreateLabel("Title", card.transform, "仙境英雄志 · 道家Q版春节多人联机战棋手游", 36, ColJadeDark, TextAnchor.MiddleLeft);
            Stretch(title.rectTransform, new Vector2(0.03f, 0.87f), new Vector2(0.65f, 0.97f));

            _serverUrlInput = CreateInputField("ServerUrlInput", card.transform, DetectDefaultPlatformUrl(), "平台服地址 (LAN/公网)");
            Stretch(_serverUrlInput.GetComponent<RectTransform>(), new Vector2(0.66f, 0.88f), new Vector2(0.86f, 0.96f));
            var btnReLogin = CreateButton("BtnReconnect", card.transform, "连接/登录", ColJadeMid, SignInPlatform);
            Stretch(btnReLogin.GetComponent<RectTransform>(), new Vector2(0.87f, 0.88f), new Vector2(0.97f, 0.96f));

            _lobbyStatusText = CreateLabel("Status", card.transform, "正在连接平台服...", 22, ColCrimson, TextAnchor.MiddleLeft);
            Stretch(_lobbyStatusText.rectTransform, new Vector2(0.03f, 0.80f), new Vector2(0.97f, 0.87f));

            // Left: Faction Portrait Preview + Companion Pet + Description
            var previewBox = CreatePanel("FactionPreview", card.transform, new Color(1f, 0.98f, 0.93f, 0.92f));
            Stretch(previewBox.GetComponent<RectTransform>(), new Vector2(0.03f, 0.22f), new Vector2(0.32f, 0.78f));
            var portGo = new GameObject("HeroImg");
            portGo.transform.SetParent(previewBox.transform, false);
            Stretch(portGo.AddComponent<RectTransform>(), new Vector2(0.08f, 0.28f), new Vector2(0.84f, 0.96f));
            _factionPreviewImg = portGo.AddComponent<Image>();
            _factionPreviewImg.preserveAspect = true;
            _factionPreviewImg.raycastTarget = false;

            // Companion Spirit Pet preview alongside hero (0 combat bonus)
            var petGo = new GameObject("CompanionPetImg");
            petGo.transform.SetParent(previewBox.transform, false);
            Stretch(petGo.AddComponent<RectTransform>(), new Vector2(0.64f, 0.26f), new Vector2(0.96f, 0.56f));
            _lobbyPetImg = petGo.AddComponent<Image>();
            _lobbyPetImg.preserveAspect = true;
            _lobbyPetImg.raycastTarget = false;
            _art.LoadSprite(_equippedPetArt, sp => { if (sp != null && _lobbyPetImg != null) _lobbyPetImg.sprite = sp; });

            var petTag = CreateLabel("PetTag", previewBox.transform, "伴行灵宠(战力+0)", 14, ColCrimson, TextAnchor.MiddleRight);
            Stretch(petTag.rectTransform, new Vector2(0.50f, 0.20f), new Vector2(0.96f, 0.27f));

            _factionDescText = CreateLabel("FactionDesc", previewBox.transform, "", 17, ColInk, TextAnchor.MiddleCenter);
            Stretch(_factionDescText.rectTransform, new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.21f));

            // Right-Top: 4 Faction Selector Row
            var facBar = CreateHBar("FactionRow", card.transform, new Vector2(0.35f, 0.67f), new Vector2(0.97f, 0.78f), 12f);
            var btnQY = CreateButton("FacQY", facBar.transform, "青云剑宗(金木)", ColJadeDark, () => SelectFaction("qingyun"));
            CreateButton("FacDX", facBar.transform, "丹霞道宫(火木)", ColCrimson, () => SelectFaction("danxia"));
            CreateButton("FacPL", facBar.transform, "蓬莱灵屿(水金)", ColJadeMid, () => SelectFaction("penglai"));
            CreateButton("FacKL", facBar.transform, "昆仑福地(土火)", ColGold, () => SelectFaction("kunlun"));

            // Right-Mid: Multiplayer Room Matchmaking & Join Bar
            _roomCodeInput = CreateInputField("RoomOrTemplateInput", card.transform, "", "输入房间号 room_xxx 或 6位PVE码");
            Stretch(_roomCodeInput.GetComponent<RectTransform>(), new Vector2(0.35f, 0.56f), new Vector2(0.68f, 0.64f));

            var btnJoin = CreateButton("BtnJoinRoom", card.transform, "加入好友房间", ColGold, OnClickJoinMatchByInput);
            Stretch(btnJoin.GetComponent<RectTransform>(), new Vector2(0.69f, 0.56f), new Vector2(0.83f, 0.64f));
            var btnRefRooms = CreateButton("BtnRefreshRooms", card.transform, "刷新房间列表", ColJadeMid, RefreshOnlineRooms);
            Stretch(btnRefRooms.GetComponent<RectTransform>(), new Vector2(0.84f, 0.56f), new Vector2(0.97f, 0.64f));

            var modeBar = CreateHBar("ModeRow", card.transform, new Vector2(0.35f, 0.44f), new Vector2(0.97f, 0.54f), 12f);
            CreateButton("BtnQuickCoop", modeBar.transform, "一键快速开黑 (PVE)", ColGold, () => OnClickQuickMatch("pve_coop"));
            CreateButton("BtnCoop", modeBar.transform, "创建 PVE 共斗房", ColJadeDark, () => OnClickCreateMatch("pve_coop"));
            CreateButton("BtnPvp", modeBar.transform, "创建 PVP 对决 (1v1/2v2)", ColCrimson, () => OnClickCreateMatch("pvp_duel"));

            var roomListPanel = CreatePanel("OnlineRoomsBox", card.transform, new Color(1f, 0.99f, 0.95f, 0.90f));
            Stretch(roomListPanel.GetComponent<RectTransform>(), new Vector2(0.35f, 0.19f), new Vector2(0.97f, 0.42f));
            _onlineRoomsText = CreateLabel("OnlineRoomsText", roomListPanel.transform, "点击【刷新房间列表】查看可一键加入的多人联机房...", 18, ColJadeDark, TextAnchor.MiddleLeft);
            Stretch(_onlineRoomsText.rectTransform, new Vector2(0.02f, 0.78f), new Vector2(0.98f, 0.98f));

            for (int i = 0; i < _roomCardBtns.Length; i++)
            {
                int idx = i;
                float y1 = 0.76f - i * 0.185f;
                float y0 = y1 - 0.165f;
                var rBtn = CreateButton($"RoomCard_{i}", roomListPanel.transform, "", ColJadeMid, () => JoinRoomById(_roomCardIds[idx]));
                Stretch(rBtn.GetComponent<RectTransform>(), new Vector2(0.02f, y0), new Vector2(0.98f, y1));
                rBtn.gameObject.SetActive(false);
                _roomCardBtns[i] = rBtn;
                _roomCardLabels[i] = rBtn.GetComponentInChildren<Text>();
            }

            // Bottom Navigation Bar: Store / Trial / Gap Bundle / Travelogue / Custom 6-Char PVE Workshop
            var navBar = CreateHBar("BottomNav", card.transform, new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.16f), 14f);
            CreateButton("NavStore", navBar.transform, "良心外观坊(0战力)", ColJadeDark, OpenStoreModal);
            CreateButton("NavTrial", navBar.transform, "1局免费试穿", ColJadeMid, () => _http.StartFreeTrial("skin_hero_spring_caishen", (ok, m) =>
            {
                SetStatus(ok ? "招财仙君 1 局免费试穿已装备（结算自动回收）" : "试穿提示: " + m);
                if (ok)
                {
                    _sfx.Play(SfxKind.Tap);
                    ApplyCosmeticVisuals("skin_hero_spring_caishen");
                    _art.LoadSprite("hero_spring_caishen.png", sp => { if (sp != null && _factionPreviewImg != null) _factionPreviewImg.sprite = sp; });
                }
            }));
            CreateButton("NavBundle", navBar.transform, "8.5折缺口礼盒报价", ColGold, () => _http.QuoteGapBundle("bundle_spring_fortune_set", (r, e) => SetStatus(e == null && r != null && r.ok ? $"缺口礼盒仅补买{r.quote.missing_items.Length}件，8.5折 ¥{r.quote.discounted_fen / 100f:0.00}" : "报价提示: " + e)));
            CreateButton("NavTravel", navBar.transform, "游历手记(永不过期)", ColJadeMid, OpenTravelogueModal);
            CreateButton("NavWorkshop", navBar.transform, "自定义6位码PVE工坊", ColCrimson, () => _pveWorkshopModal.SetActive(true));

            _gamepadNav.SetDefaultFocus(btnQY);
        }

        private void BuildMatchScreen(Transform parent)
        {
            _matchScreen = new GameObject("MatchScreen");
            _matchScreen.transform.SetParent(parent, false);
            Stretch(_matchScreen.AddComponent<RectTransform>(), Vector2.zero, Vector2.one);

            // Center Views: Overworld Map + 11x7 Hex Board
            var owGo = new GameObject("OverworldMapView");
            owGo.transform.SetParent(_matchScreen.transform, false);
            Stretch(owGo.AddComponent<RectTransform>(), Vector2.zero, Vector2.one);
            _overworldView = owGo.AddComponent<OverworldMapView>();
            _overworldView.Initialize(_art, _font);
            _overworldView.OnActionRequested += SendBattleAction;
            _overworldView.OnRequestOpenHexBattle += () => ToggleOverworldHex(false);
            _overworldView.OnRequestOpenTown += () => { if (_townModal != null) _townModal.SetActive(true); RefreshTownAndCurioModals(_lastSnap); };
            _overworldView.OnRequestOpenCurio += () => { if (_curioModal != null) _curioModal.SetActive(true); RefreshTownAndCurioModals(_lastSnap); };

            var hexGo = new GameObject("HexBoardView");
            hexGo.transform.SetParent(_matchScreen.transform, false);
            Stretch(hexGo.AddComponent<RectTransform>(), Vector2.zero, Vector2.one);
            _hexBoardView = hexGo.AddComponent<HexBoardView>();
            _hexBoardView.Initialize(_art, _juice, _sfx, _font);
            _hexBoardView.OnActionRequested += SendBattleAction;
            _hexBoardView.OnSelectionHintChanged += SetMatchHint;
            _hexBoardView.OnUnitSelected += UpdateUnitInspector;

            // Top HUD Strip
            var topBar = CreatePanel("MatchTopHud", _matchScreen.transform, new Color(0.08f, 0.22f, 0.17f, 0.92f));
            Stretch(topBar.GetComponent<RectTransform>(), new Vector2(0f, 0.91f), Vector2.one);

            _matchTopHudText = CreateLabel("TopHudTxt", topBar.transform, "联机战局加载中...", 17, Color.white, TextAnchor.MiddleLeft);
            Stretch(_matchTopHudText.rectTransform, new Vector2(0.015f, 0.1f), new Vector2(0.495f, 0.9f));

            var topBtns = CreateHBar("TopSwitchBtns", topBar.transform, new Vector2(0.50f, 0.12f), new Vector2(0.99f, 0.88f), 5f);
            CreateButton("BtnToOverworld", topBtns.transform, "大地图", ColGold, () => ToggleOverworldHex(true));
            CreateButton("BtnToHex", topBtns.transform, "六角战棋", ColJadeMid, () => ToggleOverworldHex(false));
            CreateButton("BtnTownTop", topBtns.transform, "主城", ColJadeDark, () => { _townModal.SetActive(true); RefreshTownAndCurioModals(_lastSnap); });
            var muteBtn = CreateButton("BtnMute", topBtns.transform, "音:开", ColJadeMid, () => { _sfx.ToggleMute(); if (_muteBtnLabel != null) _muteBtnLabel.text = _sfx.Muted ? "音:关" : "音:开"; });
            _muteBtnLabel = muteBtn.GetComponentInChildren<Text>();
            var shakeBtn = CreateButton("BtnShake", topBtns.transform, "震:开", ColJadeDark, () =>
            {
                bool nextOn = _juice.ShakeStrength < 0.5f;
                _juice.SetAccessibility(nextOn ? 1f : 0f, _juice.ReduceFlashing);
                if (_shakeBtnLabel != null) _shakeBtnLabel.text = nextOn ? "震:开" : "震:关";
            });
            _shakeBtnLabel = shakeBtn.GetComponentInChildren<Text>();
            var flashBtn = CreateButton("BtnFlash", topBtns.transform, "减闪:关", ColJadeMid, () =>
            {
                bool nextReduce = !_juice.ReduceFlashing;
                _juice.SetAccessibility(_juice.ShakeStrength, nextReduce);
                if (_flashBtnLabel != null) _flashBtnLabel.text = nextReduce ? "减闪:开" : "减闪:关";
            });
            _flashBtnLabel = flashBtn.GetComponentInChildren<Text>();
            CreateButton("BtnQuickSave", topBtns.transform, "暂存", ColJadeDark, () => _http.QuickSaveRoom(_activeRoomId, _activeBattleTicket, (ok, m) => SetMatchHint(ok ? "战局已云端暂存，可随时续局！" : "暂存提示: " + m)));
            CreateButton("BtnLeaveMatch", topBtns.transform, "回大厅", ColCrimson, () => { _ws.Disconnect(); _activeRoomId = ""; _activeBattleTicket = ""; ShowLobbyScreen(); RefreshOnlineRooms(); });

            // Boss Bark + Live Hint Strip
            var barkStrip = CreatePanel("BarkStrip", _matchScreen.transform, new Color(0.97f, 0.94f, 0.86f, 0.90f));
            Stretch(barkStrip.GetComponent<RectTransform>(), new Vector2(0.03f, 0.855f), new Vector2(0.97f, 0.905f));
            _bossBarkText = CreateLabel("BossBark", barkStrip.transform, "慢脑军师待命：点击己方兵堆 -> 绿色六边形移动 / 红色目标攻击", 18, ColCrimson, TextAnchor.MiddleLeft);
            Stretch(_bossBarkText.rectTransform, new Vector2(0.02f, 0f), new Vector2(0.53f, 1f));
            _matchHintText = CreateLabel("HintTxt", barkStrip.transform, "点击己方单位开始布阵", 17, ColInk, TextAnchor.MiddleRight);
            Stretch(_matchHintText.rectTransform, new Vector2(0.54f, 0f), new Vector2(0.98f, 1f));

            // Selected Unit Inspector Strip (right above bottom thumb bar)
            _unitInspectorStrip = CreatePanel("UnitInspectorStrip", _matchScreen.transform, new Color(0.11f, 0.28f, 0.21f, 0.86f));
            Stretch(_unitInspectorStrip.GetComponent<RectTransform>(), new Vector2(0.03f, 0.12f), new Vector2(0.97f, 0.155f));
            _unitInspectorText = CreateLabel("UnitInspectorTxt", _unitInspectorStrip.transform, "点击己方兵堆查看攻防属性、五行克制与剩余行动状态", 17, new Color(1f, 0.95f, 0.78f, 1f), TextAnchor.MiddleCenter);
            Stretch(_unitInspectorText.rectTransform, new Vector2(0.02f, 0f), new Vector2(0.98f, 1f));

            // Bottom Thumb-Friendly Mobile Combat & Spell Bar
            var botPanel = CreatePanel("MatchBottomBar", _matchScreen.transform, new Color(0.09f, 0.24f, 0.18f, 0.94f));
            Stretch(botPanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1f, 0.118f));
            var botBar = CreateHBar("CombatBtns", botPanel.transform, new Vector2(0.01f, 0.14f), new Vector2(0.99f, 0.86f), 6f);
            CreateButton("SpFire", botBar.transform, "离火(25蓝)", ColCrimson, () => { _sfx.Play(SfxKind.SpellFire); _hexBoardView.SetSpellTargetMode("spell_fire_rain"); });
            CreateButton("SpHeal", botBar.transform, "甘露(20蓝)", ColJadeMid, () => _hexBoardView.SetSpellTargetMode("spell_jade_heal"));
            CreateButton("SpThunder", botBar.transform, "引雷(30蓝)", ColGold, () => { _sfx.Play(SfxKind.SpellThunder); SendBattleAction(new BattleActionDto { type = "cast_spell", skill_id = "spell_thunder_chain" }); });
            CreateButton("BtnDefend", botBar.transform, "防御+35%", ColJadeDark, () => SendBattleAction(new BattleActionDto { type = "defend", unit_id = _hexBoardView.SelectedUnitId }));
            CreateButton("BtnWait", botBar.transform, "蓄势+10%暴", ColJadeMid, () => SendBattleAction(new BattleActionDto { type = "wait", unit_id = _hexBoardView.SelectedUnitId }));
            CreateButton("BtnAutoTurn", botBar.transform, "一键托管", ColGold, () => SendBattleAction(new BattleActionDto { type = "auto_turn" }));
            CreateButton("BtnCurio", botBar.transform, "奇货/祭坛", ColJadeDark, () => { _curioModal.SetActive(true); RefreshTownAndCurioModals(_lastSnap); });
            CreateButton("BtnEmote", botBar.transform, "战术表情", ColJadeMid, () => _emotePopup.SetActive(!_emotePopup.activeSelf));
            var endBtn = CreateButton("BtnEndTurn", botBar.transform, "结束回合", ColCrimson, () => SendBattleAction(new BattleActionDto { type = "end_turn" }));
            _endTurnBtnLabel = endBtn.GetComponentInChildren<Text>();
        }

        private void BuildTownModal(Transform parent)
        {
            _townModal = CreatePanel("TownModal", parent, ColOverlay);
            Stretch(_townModal.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            var box = CreatePanel("Box", _townModal.transform, ColParchment);
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f));

            _townGoldText = CreateLabel("TownTitle", box.transform, "仙山主城建设与募兵", 24, ColJadeDark, TextAnchor.MiddleLeft);
            Stretch(_townGoldText.rectTransform, new Vector2(0.04f, 0.84f), new Vector2(0.80f, 0.95f));
            var closeBtn = CreateButton("CloseTown", box.transform, "关闭", ColCrimson, () => _townModal.SetActive(false));
            Stretch(closeBtn.GetComponent<RectTransform>(), new Vector2(0.84f, 0.85f), new Vector2(0.96f, 0.94f));

            string[] ids = { "fortune_hall", "spell_tower", "barracks_lv2", "bastion_wall" };
            string[] bldgArt = { "sku_ingot_drop_skin.png", "ui_travelogue_vol1.png", "unit_kunlun_qilin.png", "bg_spring_pavilion.jpg" };
            for (int i = 0; i < 4; i++)
            {
                string bid = ids[i];
                int col = i % 2;
                int row = i / 2;
                float x0 = col == 0 ? 0.04f : 0.52f;
                float x1 = col == 0 ? 0.48f : 0.96f;
                float y1 = row == 0 ? 0.80f : 0.54f;
                float y0 = y1 - 0.22f;
                var btn = CreateButton("Build_" + bid, box.transform, bid, ColJadeDark, () => SendBattleAction(new BattleActionDto { type = "build_town", building_id = bid }));
                Stretch(btn.GetComponent<RectTransform>(), new Vector2(x0, y0), new Vector2(x1, y1));
                AttachButtonIcon(btn, bldgArt[i], new Vector2(0.03f, 0.14f), new Vector2(0.24f, 0.86f), new Vector2(0.26f, 0.06f), new Vector2(0.96f, 0.94f));
                _townBuildBtns[i] = btn;
                _townBuildLabels[i] = btn.GetComponentInChildren<Text>();
            }

            var recBar = CreateHBar("RecruitBar", box.transform, new Vector2(0.04f, 0.07f), new Vector2(0.96f, 0.23f), 14f);
            CreateButton("RecMain", recBar.transform, "主城募兵 · 补充主将 (100金)", ColGold, () => SendBattleAction(new BattleActionDto { type = "recruit_stack", unit_id = "hero_" + _localPlayerId }));
            CreateButton("RecRanged", recBar.transform, "主城募兵 · 补充远程 (100金)", ColJadeMid, () => SendBattleAction(new BattleActionDto { type = "recruit_stack", unit_id = "hero_" + _localPlayerId + "_ranged" }));
            CreateButton("RecFront", recBar.transform, "主城募兵 · 补充前排 (100金)", ColCrimson, () => SendBattleAction(new BattleActionDto { type = "recruit_stack", unit_id = "hero_" + _localPlayerId + "_front" }));
            _townModal.SetActive(false);
        }

        private void BuildCurioModal(Transform parent)
        {
            _curioModal = CreatePanel("CurioModal", parent, ColOverlay);
            Stretch(_curioModal.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            var box = CreatePanel("Box", _curioModal.transform, ColParchment);
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.16f, 0.20f), new Vector2(0.84f, 0.80f));

            _curioGoldText = CreateLabel("CurioTitle", box.transform, "新春奇货摊 & 祈福祭坛", 24, ColJadeDark, TextAnchor.MiddleLeft);
            Stretch(_curioGoldText.rectTransform, new Vector2(0.04f, 0.82f), new Vector2(0.80f, 0.94f));
            var closeBtn = CreateButton("CloseCurio", box.transform, "关闭", ColCrimson, () => _curioModal.SetActive(false));
            Stretch(closeBtn.GetComponent<RectTransform>(), new Vector2(0.84f, 0.83f), new Vector2(0.96f, 0.93f));

            string[] itemIds = { "curio_crit_scroll", "curio_heal_gourd", "curio_mana_tea" };
            string[] curioArt = { "ui_crit_calligraphy.png", "pet_jade_rabbit_default.png", "sku_wardrobe_4in1.png" };
            for (int i = 0; i < 3; i++)
            {
                string cid = itemIds[i];
                float x0 = 0.04f + i * 0.315f;
                float x1 = x0 + 0.29f;
                var btn = CreateButton("Curio_" + cid, box.transform, cid, ColJadeDark, () => SendBattleAction(new BattleActionDto { type = "buy_curio", item_id = cid }));
                Stretch(btn.GetComponent<RectTransform>(), new Vector2(x0, 0.34f), new Vector2(x1, 0.76f));
                AttachButtonIcon(btn, curioArt[i], new Vector2(0.18f, 0.40f), new Vector2(0.82f, 0.94f), new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.39f));
                _curioBtns[i] = btn;
                _curioLabels[i] = btn.GetComponentInChildren<Text>();
            }

            var altarBtn = CreateButton("BtnAltarModal", box.transform, "高风险祈福祭坛：献祭主将 20% 当前血量 → 永久换取当局 +25%暴击 & +15%攻击", ColCrimson, () => SendBattleAction(new BattleActionDto { type = "altar_sacrifice" }));
            Stretch(altarBtn.GetComponent<RectTransform>(), new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.26f));
            _curioModal.SetActive(false);
        }

        private void BuildEmotePopup(Transform parent)
        {
            _emotePopup = CreatePanel("EmotePopup", parent, new Color(0.10f, 0.26f, 0.19f, 0.95f));
            Stretch(_emotePopup.GetComponent<RectTransform>(), new Vector2(0.18f, 0.16f), new Vector2(0.82f, 0.27f));
            var bar = CreateHBar("EmoteBtns", _emotePopup.transform, new Vector2(0.02f, 0.14f), new Vector2(0.98f, 0.86f), 8f);
            CreateButton("Em1", bar.transform, "集火年兽!", ColCrimson, () => SendQuickEmote("focus_boss"));
            CreateButton("Em2", bar.transform, "留怪连携!", ColGold, () => SendQuickEmote("combo_ready"));
            CreateButton("Em3", bar.transform, "新春大吉!", ColJadeMid, () => SendQuickEmote("gg_spring"));
            CreateButton("Em4", bar.transform, "漂亮暴击!", ColCrimson, () => SendQuickEmote("nice_crit"));
            CreateButton("Em5", bar.transform, "等我加盾", ColJadeDark, () => SendQuickEmote("wait_me"));
            _emotePopup.SetActive(false);
        }

        private void SendQuickEmote(string emoteId)
        {
            if (_emotePopup != null) _emotePopup.SetActive(false);
            SendBattleAction(new BattleActionDto { type = "emote", emote_id = emoteId });
        }

        private void BuildInfoModal(Transform parent)
        {
            _infoModal = CreatePanel("InfoModal", parent, ColOverlay);
            Stretch(_infoModal.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            var box = CreatePanel("Box", _infoModal.transform, ColParchment);
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f));
            _infoModalTitle = CreateLabel("Title", box.transform, "", 28, ColJadeDark, TextAnchor.MiddleLeft);
            Stretch(_infoModalTitle.rectTransform, new Vector2(0.16f, 0.84f), new Vector2(0.80f, 0.95f));
            var infoIconGo = new GameObject("TravelogueIcon");
            infoIconGo.transform.SetParent(box.transform, false);
            Stretch(infoIconGo.AddComponent<RectTransform>(), new Vector2(0.04f, 0.81f), new Vector2(0.14f, 0.96f));
            _infoModalIcon = infoIconGo.AddComponent<Image>();
            _infoModalIcon.preserveAspect = true;
            _infoModalIcon.raycastTarget = false;
            _art.LoadSprite("ui_travelogue_vol1.png", sp => { if (sp != null && _infoModalIcon != null) _infoModalIcon.sprite = sp; });
            var closeBtn = CreateButton("Close", box.transform, "关闭", ColCrimson, () => _infoModal.SetActive(false));
            Stretch(closeBtn.GetComponent<RectTransform>(), new Vector2(0.84f, 0.85f), new Vector2(0.96f, 0.94f));
            _infoModalBody = CreateLabel("Body", box.transform, "", 20, ColInk, TextAnchor.UpperLeft);
            Stretch(_infoModalBody.rectTransform, new Vector2(0.04f, 0.18f), new Vector2(0.96f, 0.82f));
            _infoClaimBtn = CreateButton("BtnClaimTravelogue", box.transform, "领取当前游历手记纯外观奖励(0战力)", ColGold, () =>
            {
                _http.ClaimTravelogue(_travelogueClaimVolId, _travelogueClaimLevel, (ok, msg) =>
                {
                    if (ok) { _sfx.Play(SfxKind.Coin); OpenTravelogueModal(); }
                    else SetStatus("领取提示: " + msg);
                });
            });
            Stretch(_infoClaimBtn.GetComponent<RectTransform>(), new Vector2(0.24f, 0.05f), new Vector2(0.76f, 0.15f));
            _infoClaimBtn.gameObject.SetActive(false);
        }

        private void BuildStoreModal(Transform parent)
        {
            _storeModal = CreatePanel("StoreModal", parent, ColOverlay);
            Stretch(_storeModal.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            var box = CreatePanel("StoreBox", _storeModal.transform, ColParchment);
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f));

            _storeHeaderText = CreateLabel("StoreTitle", box.transform, "良心外观坊（战力+0 · 零抽卡）", 26, ColJadeDark, TextAnchor.MiddleLeft);
            Stretch(_storeHeaderText.rectTransform, new Vector2(0.03f, 0.88f), new Vector2(0.62f, 0.97f));

            _giftRecipientInput = CreateInputField("GiftRecipientInput", box.transform, "", "赠礼好友PlayerID(选填)");
            Stretch(_giftRecipientInput.GetComponent<RectTransform>(), new Vector2(0.63f, 0.89f), new Vector2(0.84f, 0.96f));

            var closeBtn = CreateButton("CloseStore", box.transform, "关闭", ColCrimson, () => _storeModal.SetActive(false));
            Stretch(closeBtn.GetComponent<RectTransform>(), new Vector2(0.86f, 0.89f), new Vector2(0.97f, 0.96f));

            _storeStatusText = CreateLabel("StoreStatus", box.transform, "", 18, ColCrimson, TextAnchor.MiddleLeft);
            Stretch(_storeStatusText.rectTransform, new Vector2(0.03f, 0.81f), new Vector2(0.97f, 0.88f));

            for (int i = 0; i < 6; i++)
            {
                int slot = i;
                int col = i % 3;
                int row = i / 3;
                float x0 = 0.03f + col * 0.32f;
                float x1 = x0 + 0.30f;
                float y1 = row == 0 ? 0.79f : 0.44f;
                float y0 = y1 - 0.32f;

                var card = CreatePanel($"SkuCard_{i}", box.transform, new Color(1f, 0.99f, 0.95f, 0.96f));
                Stretch(card.GetComponent<RectTransform>(), new Vector2(x0, y0), new Vector2(x1, y1));

                var imgGo = new GameObject("Thumb");
                imgGo.transform.SetParent(card.transform, false);
                Stretch(imgGo.AddComponent<RectTransform>(), new Vector2(0.04f, 0.30f), new Vector2(0.40f, 0.94f));
                var img = imgGo.AddComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;

                var ttl = CreateLabel("NamePrice", card.transform, "", 16, ColInk, TextAnchor.MiddleLeft);
                Stretch(ttl.rectTransform, new Vector2(0.43f, 0.32f), new Vector2(0.96f, 0.94f));

                var btnRow = CreateHBar("ActRow", card.transform, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.27f), 6f);
                var buyBtn = CreateButton("Buy", btnRow.transform, "购买", ColGold, () => OnClickStoreCardBuy(slot));
                var triBtn = CreateButton("Trial", btnRow.transform, "试穿1局", ColJadeMid, () => OnClickStoreCardTrial(slot));
                var gftBtn = CreateButton("Gift", btnRow.transform, "赠礼", ColCrimson, () => OnClickStoreCardGift(slot));

                _skuCardRoots[i] = card;
                _skuCardImgs[i] = img;
                _skuCardTitles[i] = ttl;
                _skuCardBuyBtns[i] = buyBtn;
                _skuCardBuyLabels[i] = buyBtn.GetComponentInChildren<Text>();
                _skuCardTrialBtns[i] = triBtn;
                _skuCardGiftBtns[i] = gftBtn;
            }

            var pageBar = CreateHBar("StorePageBar", box.transform, new Vector2(0.32f, 0.02f), new Vector2(0.68f, 0.10f), 16f);
            CreateButton("PrevPage", pageBar.transform, "上一页", ColJadeDark, () => { _storePage--; RenderStorePage(); });
            CreateButton("NextPage", pageBar.transform, "下一页", ColJadeMid, () => { _storePage++; RenderStorePage(); });
            _storeModal.SetActive(false);
        }

        private void BuildPveWorkshopModal(Transform parent)
        {
            _pveWorkshopModal = CreatePanel("PveWorkshopModal", parent, ColOverlay);
            Stretch(_pveWorkshopModal.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            var box = CreatePanel("Box", _pveWorkshopModal.transform, ColParchment);
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.14f, 0.10f), new Vector2(0.86f, 0.90f));

            var ttl = CreateLabel("Title", box.transform, "自定义 PVE 战术工坊（生成 6 位分享码一键开黑）", 25, ColJadeDark, TextAnchor.MiddleLeft);
            Stretch(ttl.rectTransform, new Vector2(0.04f, 0.87f), new Vector2(0.80f, 0.96f));
            var closeBtn = CreateButton("Close", box.transform, "取消", ColCrimson, () => _pveWorkshopModal.SetActive(false));
            Stretch(closeBtn.GetComponent<RectTransform>(), new Vector2(0.84f, 0.88f), new Vector2(0.96f, 0.95f));

            _pveNameInput = CreateInputField("PveTplName", box.transform, "新春双脑挑战局", "输入模板名称 (2~40字)");
            Stretch(_pveNameInput.GetComponent<RectTransform>(), new Vector2(0.04f, 0.78f), new Vector2(0.48f, 0.85f));
            _pveSliderLabel = CreateLabel("SliderSummary", box.transform, "", 17, ColCrimson, TextAnchor.MiddleLeft);
            Stretch(_pveSliderLabel.rectTransform, new Vector2(0.50f, 0.78f), new Vector2(0.96f, 0.85f));

            var persBar = CreateHBar("PersBar", box.transform, new Vector2(0.04f, 0.67f), new Vector2(0.96f, 0.75f), 10f);
            CreateButton("P1", persBar.transform, "绕背(flanker)", ColJadeDark, () => { _pvePersonality = "flanker"; UpdatePveLabel(); });
            CreateButton("P2", persBar.transform, "风筝(kiter)", ColJadeMid, () => { _pvePersonality = "kiter"; UpdatePveLabel(); });
            CreateButton("P3", persBar.transform, "断救(disruptor)", ColGold, () => { _pvePersonality = "disruptor"; UpdatePveLabel(); });
            CreateButton("P4", persBar.transform, "虚晃(feinter)", ColCrimson, () => { _pvePersonality = "feinter"; UpdatePveLabel(); });

            _hpSlider = CreateLabeledSlider(box.transform, "敌军血量倍率 [0.6 - 2.5]", 0.6f, 2.5f, 1.3f, new Vector2(0.04f, 0.56f), new Vector2(0.96f, 0.64f));
            _spdSlider = CreateLabeledSlider(box.transform, "敌军移速倍率 [0.7 - 1.5]", 0.7f, 1.5f, 1.1f, new Vector2(0.04f, 0.46f), new Vector2(0.96f, 0.54f));
            _spawnSlider = CreateLabeledSlider(box.transform, "刷怪编队倍率 [0.5 - 2.0]", 0.5f, 2.0f, 1.2f, new Vector2(0.04f, 0.36f), new Vector2(0.96f, 0.44f));
            _feintSlider = CreateLabeledSlider(box.transform, "假动作破绽频率 [0.0 - 1.0]", 0.0f, 1.0f, 0.7f, new Vector2(0.04f, 0.26f), new Vector2(0.96f, 0.34f));

            var togBar = CreateHBar("PveToggles", box.transform, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.24f), 14f);
            var llmBtn = CreateButton("BtnToggleLlm", togBar.transform, "免费大模型军师: 开", ColJadeMid, () =>
            {
                _pveEnableLlm = !_pveEnableLlm;
                if (_pveLlmToggleLbl != null) _pveLlmToggleLbl.text = _pveEnableLlm ? "免费大模型军师: 开" : "免费大模型军师: 关(本地启发式)";
                UpdatePveLabel();
            });
            _pveLlmToggleLbl = llmBtn.GetComponentInChildren<Text>();
            var easterBtn = CreateButton("BtnToggleEaster", togBar.transform, "趣味彩蛋(财神红包雨): 开", ColGold, () =>
            {
                _pveEnableEaster = !_pveEnableEaster;
                if (_pveEasterToggleLbl != null) _pveEasterToggleLbl.text = _pveEnableEaster ? "趣味彩蛋(财神红包雨): 开" : "趣味彩蛋(财神红包雨): 关";
                UpdatePveLabel();
            });
            _pveEasterToggleLbl = easterBtn.GetComponentInChildren<Text>();

            var createBtn = CreateButton("BtnGenCode", box.transform, "生成 6 位分享码并回填开房框", ColJadeDark, OnClickCreateCustomTemplateFromWorkshop);
            Stretch(createBtn.GetComponent<RectTransform>(), new Vector2(0.20f, 0.04f), new Vector2(0.80f, 0.13f));
            UpdatePveLabel();
        }

        private void UpdatePveLabel()
        {
            if (_pveSliderLabel == null) return;
            _pveSliderLabel.text = $"{_pvePersonality} | 血{(_hpSlider != null ? _hpSlider.value : 1.3f):0.0}x 速{(_spdSlider != null ? _spdSlider.value : 1.1f):0.0}x 兵{(_spawnSlider != null ? _spawnSlider.value : 1.2f):0.0}x 晃{(_feintSlider != null ? _feintSlider.value : 0.7f):0.0}";
        }

        private void BuildLevelUpModal(Transform parent)
        {
            _levelUpModal = CreatePanel("LevelUpModal", parent, ColOverlay);
            Stretch(_levelUpModal.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            var box = CreatePanel("Box", _levelUpModal.transform, ColParchment);
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.14f, 0.18f), new Vector2(0.86f, 0.82f));

            _levelUpPromptText = CreateLabel("Prompt", box.transform, "英雄升级！三选一道法天赋", 26, ColJadeDark, TextAnchor.MiddleCenter);
            Stretch(_levelUpPromptText.rectTransform, new Vector2(0.04f, 0.80f), new Vector2(0.96f, 0.94f));

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float x0 = 0.04f + i * 0.315f;
                float x1 = x0 + 0.29f;
                var pickBtn = CreateButton($"Pick_{i}", box.transform, "天赋", ColJadeDark, () =>
                {
                    if (_lastSnap != null && _lastSnap.level_choices != null && idx < _lastSnap.level_choices.Length)
                        SendBattleAction(new BattleActionDto { type = "pick_skill", skill_id = _lastSnap.level_choices[idx].skill_id });
                });
                Stretch(pickBtn.GetComponent<RectTransform>(), new Vector2(x0, 0.32f), new Vector2(x1, 0.76f));
                _talentPickBtns[i] = pickBtn;
                _talentPickLabels[i] = pickBtn.GetComponentInChildren<Text>();

                var banBtn = CreateButton($"Banish_{i}", box.transform, "封印 Banish", ColCrimson, () =>
                {
                    if (_lastSnap != null && _lastSnap.level_choices != null && idx < _lastSnap.level_choices.Length)
                        SendBattleAction(new BattleActionDto { type = "banish", skill_id = _lastSnap.level_choices[idx].skill_id });
                });
                Stretch(banBtn.GetComponent<RectTransform>(), new Vector2(x0, 0.20f), new Vector2(x1, 0.30f));
                _talentBanishBtns[i] = banBtn;
            }

            var utilBar = CreateHBar("UtilBar", box.transform, new Vector2(0.18f, 0.05f), new Vector2(0.82f, 0.16f), 20f);
            CreateButton("BtnReroll", utilBar.transform, "免费重随 Reroll", ColGold, () => SendBattleAction(new BattleActionDto { type = "reroll" }));
            CreateButton("BtnSkip", utilBar.transform, "跳过换 80 金元宝", ColJadeMid, () => SendBattleAction(new BattleActionDto { type = "skip_upgrade" }));
        }

        private void BuildSettlementModal(Transform parent)
        {
            _settlementModal = CreatePanel("SettlementModal", parent, ColOverlay);
            Stretch(_settlementModal.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            var box = CreatePanel("Box", _settlementModal.transform, ColParchment);
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.82f));

            var frameGo = new GameObject("ShareCardFrameBg");
            frameGo.transform.SetParent(box.transform, false);
            Stretch(frameGo.AddComponent<RectTransform>(), Vector2.zero, Vector2.one);
            _settlementFrameImg = frameGo.AddComponent<Image>();
            _settlementFrameImg.color = Color.white;
            _settlementFrameImg.raycastTarget = false;
            _art.LoadSprite("ui_share_card_frame.png", sp => { if (sp != null && _settlementFrameImg != null) _settlementFrameImg.sprite = sp; });

            var petGo = new GameObject("SettleCompanionPet");
            petGo.transform.SetParent(box.transform, false);
            Stretch(petGo.AddComponent<RectTransform>(), new Vector2(0.73f, 0.30f), new Vector2(0.91f, 0.72f));
            _settlementPetImg = petGo.AddComponent<Image>();
            _settlementPetImg.preserveAspect = true;
            _settlementPetImg.raycastTarget = false;
            _art.LoadSprite(_equippedPetArt, sp => { if (sp != null && _settlementPetImg != null) _settlementPetImg.sprite = sp; });

            _settlementText = CreateLabel("Summary", box.transform, "", 23, ColJadeDark, TextAnchor.MiddleCenter);
            Stretch(_settlementText.rectTransform, new Vector2(0.09f, 0.26f), new Vector2(0.72f, 0.85f));

            var bar = CreateHBar("SettleBtns", box.transform, new Vector2(0.14f, 0.08f), new Vector2(0.86f, 0.22f), 20f);
            CreateButton("BtnAgain", bar.transform, "再来一局", ColJadeDark, () => { _ws.Disconnect(); ApplyCosmeticVisuals(null); OnClickCreateMatch("pve_coop"); });
            CreateButton("BtnBack", bar.transform, "返回征战大厅", ColGold, () => { _ws.Disconnect(); _activeRoomId = ""; _activeBattleTicket = ""; ApplyCosmeticVisuals(null); ShowLobbyScreen(); RefreshOnlineRooms(); });
        }

        private Slider CreateLabeledSlider(Transform parent, string label, float min, float max, float val, Vector2 aMin, Vector2 aMax)
        {
            var row = new GameObject("SliderRow_" + label);
            row.transform.SetParent(parent, false);
            Stretch(row.AddComponent<RectTransform>(), aMin, aMax);

            var lbl = CreateLabel("Lbl", row.transform, label, 19, ColInk, TextAnchor.MiddleLeft);
            Stretch(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0.42f, 1f));

            var sGo = new GameObject("Slider");
            sGo.transform.SetParent(row.transform, false);
            Stretch(sGo.AddComponent<RectTransform>(), new Vector2(0.44f, 0.22f), new Vector2(0.98f, 0.78f));
            var bg = sGo.AddComponent<Image>();
            bg.color = new Color(0.80f, 0.76f, 0.66f, 1f);

            var handleArea = new GameObject("HandleArea");
            handleArea.transform.SetParent(sGo.transform, false);
            Stretch(handleArea.AddComponent<RectTransform>(), Vector2.zero, Vector2.one);

            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(28f, 0f);
            var hImg = handle.AddComponent<Image>();
            hImg.color = ColJadeDark;

            var slider = sGo.AddComponent<Slider>();
            slider.handleRect = hRt;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = val;
            slider.onValueChanged.AddListener(_ => UpdatePveLabel());
            return slider;
        }

        private InputField CreateInputField(string name, Transform parent, string initialText, string placeholder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            bg.color = Color.white;

            var txt = CreateLabel("Text", go.transform, "", 20, ColInk, TextAnchor.MiddleLeft);
            Stretch(txt.rectTransform, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f));
            var ph = CreateLabel("Placeholder", go.transform, placeholder, 18, new Color(0.45f, 0.45f, 0.45f, 0.8f), TextAnchor.MiddleLeft);
            Stretch(ph.rectTransform, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f));

            var input = go.AddComponent<InputField>();
            input.textComponent = txt;
            input.placeholder = ph;
            input.text = initialText;
            return input;
        }

        private GameObject CreateHBar(string name, Transform parent, Vector2 min, Vector2 max, float spacing)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Stretch(go.AddComponent<RectTransform>(), min, max);
            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return go;
        }

        private GameObject CreatePanel(string name, Transform parent, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = true;
            return go;
        }

        private Text CreateLabel(string name, Transform parent, string text, int fontSize, Color col, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = fontSize;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private Button CreateButton(string name, Transform parent, string label, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.Automatic;
            btn.navigation = nav;

            var txt = CreateLabel("Label", go.transform, label, 20, Color.white, TextAnchor.MiddleCenter);
            Stretch(txt.rectTransform, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f));
            return btn;
        }

        private void AttachButtonIcon(Button btn, string artFile, Vector2 iconMin, Vector2 iconMax, Vector2 lblMin, Vector2 lblMax)
        {
            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(btn.transform, false);
            Stretch(iconGo.AddComponent<RectTransform>(), iconMin, iconMax);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            _art.LoadSprite(artFile, sp => { if (sp != null && iconImg != null) iconImg.sprite = sp; });
            var lbl = btn.GetComponentInChildren<Text>();
            if (lbl != null) Stretch(lbl.rectTransform, lblMin, lblMax);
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
