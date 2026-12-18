using System.Text;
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
        private Text _infoModalTitle;
        private Text _infoModalBody;
        private GameObject _pveWorkshopModal;
        private GameObject _levelUpModal;
        private GameObject _settlementModal;
        private Text _settlementText;

        // Lobby widgets
        private Image _lobbyBg;
        private Image _factionPreviewImg;
        private Text _lobbyStatusText;
        private Text _factionDescText;
        private Text _onlineRoomsText;
        private InputField _roomCodeInput;
        private InputField _serverUrlInput;

        // PVE Workshop sliders
        private Slider _hpSlider;
        private Slider _spdSlider;
        private Slider _feintSlider;
        private Text _pveSliderLabel;
        private string _pvePersonality = "feinter";

        // Match HUD widgets
        private Text _matchTopHudText;
        private Text _matchHintText;
        private Text _bossBarkText;
        private Text _levelUpPromptText;
        private readonly Button[] _talentPickBtns = new Button[3];
        private readonly Text[] _talentPickLabels = new Text[3];
        private readonly Button[] _talentBanishBtns = new Button[3];

        // State
        private string _selectedFaction = "qingyun";
        private string _activeRoomId = "";
        private string _lastTemplateCode = "";
        private string _localPlayerId = "";
        private RoomSnapshotDto _lastSnap;
        private bool _showingOverworld;

        private void Awake()
        {
            _platform = PlatformServiceFactory.Create();
            _http = gameObject.AddComponent<PlatformHttpClient>();
            _ws = gameObject.AddComponent<BattleWebSocketClient>();
            _juice = gameObject.AddComponent<CombatJuiceController>();
            _gamepadNav = gameObject.AddComponent<ConsoleGamepadNavigator>();
            _art = gameObject.AddComponent<RuntimeArtLoader>();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            EnsureEventSystem();
            BuildFullUI();
        }

        private void OnEnable()
        {
            _ws.OnEnvelopeReceived += HandleBattleEnvelope;
            _ws.OnError += err => SetStatus("联机提示: " + err);
        }

        private void OnDisable()
        {
            _ws.OnEnvelopeReceived -= HandleBattleEnvelope;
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
                    SetStatus($"欢迎 {resp.display_name} [{resp.platform}] · 默认玉兔灵宠已到账 · 零数值良心服");
                    RefreshOnlineRooms();
                });
            });
        }

        private void ApplyServerUrlFromInput()
        {
            if (_serverUrlInput == null || string.IsNullOrWhiteSpace(_serverUrlInput.text)) return;
            string pUrl = _serverUrlInput.text.Trim().TrimEnd('/');
            string bUrl = pUrl.Contains(":8080") ? pUrl.Replace(":8080", ":8090") : pUrl;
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
                spriteFile = "boss_nianshou_general.png";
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
                if (_onlineRoomsText == null) return;
                if (err != null || res == null || res.rooms == null || res.rooms.Length == 0)
                {
                    _onlineRoomsText.text = "当前暂无活跃房间：点击上方【创建PVE共斗】或【创建PVP对决】立即开黑！";
                    return;
                }
                var sb = new StringBuilder("【在线联机房间（输入房号即可加入）】\n");
                for (int i = 0; i < res.rooms.Length && i < 4; i++)
                {
                    var rm = res.rooms[i];
                    sb.AppendLine($"• {rm.room_id} | {rm.mode} | 第{rm.round}回合 | 模板:{(string.IsNullOrEmpty(rm.template_code) ? "标准" : rm.template_code)}");
                }
                _onlineRoomsText.text = sb.ToString();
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
            _platform.InviteFriendToRoom(_activeRoomId, res.room.template_code);
            ShowMatchScreen(false);
            SetMatchHint($"已连接房间 [{_activeRoomId}]（已复制邀请码），正在同步六边形战棋...");
            _ws.Connect(res.battle_ws_url, res.battle_ticket);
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
                if (_bossBarkText != null)
                    _bossBarkText.text = $"慢脑军师({env.directive.source}): 「{env.directive.boss_bark}」";
            }
            if (env.type == "welcome" && !string.IsNullOrEmpty(_selectedFaction) && _selectedFaction != "qingyun")
            {
                SendBattleAction(new BattleActionDto { type = "select_faction", faction = _selectedFaction });
            }
            if (env.snapshot != null)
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
                string feverStr = sn.fever_rounds_left > 0 ? $"狂潮生效({sn.fever_rounds_left}回合!)" : $"狂潮 {sn.fever_streak}/5";
                _matchTopHudText.text = $"房:{sn.room_id} | Lv.{lv} | 第{sn.round}回合 | 金元宝 {sn.match_gold}(+{sn.gold_per_round}) | 法力 {mana}/{maxMana} | {feverStr}";
            }
            if (sn.macro_directive != null && !string.IsNullOrEmpty(sn.macro_directive.boss_bark) && _bossBarkText != null)
            {
                _bossBarkText.text = $"慢脑军师({sn.macro_directive.source}): 「{sn.macro_directive.boss_bark}」";
            }
            if (sn.recent_events != null && sn.recent_events.Length > 0)
            {
                var lastEv = sn.recent_events[sn.recent_events.Length - 1];
                SetMatchHint(lastEv.detail);
            }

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

        private void ShowLobbyScreen()
        {
            _lobbyScreen.SetActive(true);
            _matchScreen.SetActive(false);
            _infoModal.SetActive(false);
            _pveWorkshopModal.SetActive(false);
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
            _levelUpModal.SetActive(false);
            _settlementModal.SetActive(false);
        }

        private void ToggleOverworldHex(bool showOverworld)
        {
            _showingOverworld = showOverworld;
            _overworldView.gameObject.SetActive(showOverworld);
            _hexBoardView.gameObject.SetActive(!showOverworld);
        }

        private void OpenStoreModal()
        {
            _infoModal.SetActive(true);
            _infoModalTitle.text = "良心外观坊（硬红线 combat_bonus == 0 · 零抽卡）";
            _infoModalBody.text = "正在拉取平台服商城清单...";
            _http.FetchCatalog(_platform.PlatformId, (cat, err) =>
            {
                if (err != null || cat == null) { _infoModalBody.text = "拉取失败: " + err; return; }
                var sb = new StringBuilder();
                if (cat.policy != null && cat.policy.hide_real_money_iap)
                    sb.AppendLine("【国内无版号小游戏合规模式】已物理隐藏所有真钱内购与好友赠礼。\n");
                if (cat.items != null)
                {
                    for (int i = 0; i < cat.items.Length; i++)
                    {
                        var s = cat.items[i];
                        sb.AppendLine($"• {s.name}  ¥{s.price_fen / 100f:0.##}  [战力+{s.combat_bonus}] {(s.supports_trial ? "[支持1局试穿]" : "")}");
                    }
                }
                _infoModalBody.text = sb.ToString();
            });
        }

        private void OpenTravelogueModal()
        {
            _infoModal.SetActive(true);
            _infoModalTitle.text = "游历手记书架（永不过期 · 绝不清零逼肝）";
            _infoModalBody.text = "正在读取游历进度...";
            _http.FetchTravelogue((res, err) =>
            {
                if (err != null || res == null || res.volumes == null) { _infoModalBody.text = "读取失败: " + err; return; }
                var sb = new StringBuilder();
                for (int i = 0; i < res.volumes.Length; i++)
                {
                    var v = res.volumes[i];
                    sb.AppendLine($"• {v.volume_id} | Lv.{v.level} (XP {v.xp}) | 永不过期:{v.never_expires} | 已领:{(v.claimed_levels != null ? v.claimed_levels.Length : 0)} 档");
                }
                _infoModalBody.text = sb.ToString();
            });
        }

        private void OnClickCreateCustomTemplateFromWorkshop()
        {
            var req = new PveTemplateCreateDto
            {
                name = "手游自定义双脑局",
                personality = _pvePersonality,
                hp_mult = _hpSlider != null ? _hpSlider.value : 1.3f,
                speed_mult = _spdSlider != null ? _spdSlider.value : 1.1f,
                spawn_rate_mult = 1.2f,
                feint_freq = _feintSlider != null ? _feintSlider.value : 0.7f,
                enable_llm = true,
                enable_easter = true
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
            if (_lobbyStatusText != null) _lobbyStatusText.text = msg;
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
            BuildPveWorkshopModal(safeGo.transform);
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

            _serverUrlInput = CreateInputField("ServerUrlInput", card.transform, "http://127.0.0.1:8080", "平台服地址 (LAN/公网)");
            Stretch(_serverUrlInput.GetComponent<RectTransform>(), new Vector2(0.66f, 0.88f), new Vector2(0.86f, 0.96f));
            var btnReLogin = CreateButton("BtnReconnect", card.transform, "连接/登录", ColJadeMid, SignInPlatform);
            Stretch(btnReLogin.GetComponent<RectTransform>(), new Vector2(0.87f, 0.88f), new Vector2(0.97f, 0.96f));

            _lobbyStatusText = CreateLabel("Status", card.transform, "正在连接平台服...", 22, ColCrimson, TextAnchor.MiddleLeft);
            Stretch(_lobbyStatusText.rectTransform, new Vector2(0.03f, 0.80f), new Vector2(0.97f, 0.87f));

            // Left: Faction Portrait Preview + Description
            var previewBox = CreatePanel("FactionPreview", card.transform, new Color(1f, 0.98f, 0.93f, 0.9f));
            Stretch(previewBox.GetComponent<RectTransform>(), new Vector2(0.03f, 0.34f), new Vector2(0.32f, 0.78f));
            var portGo = new GameObject("HeroImg");
            portGo.transform.SetParent(previewBox.transform, false);
            Stretch(portGo.AddComponent<RectTransform>(), new Vector2(0.10f, 0.24f), new Vector2(0.90f, 0.96f));
            _factionPreviewImg = portGo.AddComponent<Image>();
            _factionPreviewImg.preserveAspect = true;
            _factionPreviewImg.raycastTarget = false;

            _factionDescText = CreateLabel("FactionDesc", previewBox.transform, "", 18, ColInk, TextAnchor.MiddleCenter);
            Stretch(_factionDescText.rectTransform, new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.24f));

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

            var modeBar = CreateHBar("ModeRow", card.transform, new Vector2(0.35f, 0.44f), new Vector2(0.97f, 0.54f), 14f);
            CreateButton("BtnCoop", modeBar.transform, "创建 PVE 双脑联机共斗 (1-4人)", ColJadeDark, () => OnClickCreateMatch("pve_coop"));
            CreateButton("BtnPvp", modeBar.transform, "创建 PVP 仙宗联机对决 (1v1/2v2)", ColCrimson, () => OnClickCreateMatch("pvp_duel"));

            var roomListPanel = CreatePanel("OnlineRoomsBox", card.transform, new Color(1f, 0.99f, 0.95f, 0.88f));
            Stretch(roomListPanel.GetComponent<RectTransform>(), new Vector2(0.35f, 0.20f), new Vector2(0.97f, 0.42f));
            _onlineRoomsText = CreateLabel("OnlineRoomsText", roomListPanel.transform, "点击【刷新房间列表】查看可加入的多人联机房...", 19, ColInk, TextAnchor.UpperLeft);
            Stretch(_onlineRoomsText.rectTransform, new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.94f));

            // Bottom Navigation Bar: Store / Trial / Gap Bundle / Travelogue / Custom 6-Char PVE Workshop
            var navBar = CreateHBar("BottomNav", card.transform, new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.16f), 14f);
            CreateButton("NavStore", navBar.transform, "良心外观坊(0战力)", ColJadeDark, OpenStoreModal);
            CreateButton("NavTrial", navBar.transform, "1局免费试穿", ColJadeMid, () => _http.StartFreeTrial("skin_hero_spring_caishen", (ok, m) => SetStatus(ok ? "招财仙君 1 局免费试穿已装备（结算自动回收）" : "试穿提示: " + m)));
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

            var hexGo = new GameObject("HexBoardView");
            hexGo.transform.SetParent(_matchScreen.transform, false);
            Stretch(hexGo.AddComponent<RectTransform>(), Vector2.zero, Vector2.one);
            _hexBoardView = hexGo.AddComponent<HexBoardView>();
            _hexBoardView.Initialize(_art, _juice, _font);
            _hexBoardView.OnActionRequested += SendBattleAction;
            _hexBoardView.OnSelectionHintChanged += SetMatchHint;

            // Top HUD Strip
            var topBar = CreatePanel("MatchTopHud", _matchScreen.transform, new Color(0.08f, 0.22f, 0.17f, 0.90f));
            Stretch(topBar.GetComponent<RectTransform>(), new Vector2(0f, 0.91f), Vector2.one);

            _matchTopHudText = CreateLabel("TopHudTxt", topBar.transform, "联机战局加载中...", 21, Color.white, TextAnchor.MiddleLeft);
            Stretch(_matchTopHudText.rectTransform, new Vector2(0.02f, 0.1f), new Vector2(0.64f, 0.9f));

            var topBtns = CreateHBar("TopSwitchBtns", topBar.transform, new Vector2(0.65f, 0.12f), new Vector2(0.99f, 0.88f), 8f);
            CreateButton("BtnToOverworld", topBtns.transform, "大地图探索", ColGold, () => ToggleOverworldHex(true));
            CreateButton("BtnToHex", topBtns.transform, "六边形战棋", ColJadeMid, () => ToggleOverworldHex(false));
            CreateButton("BtnQuickSave", topBtns.transform, "暂存续局", ColJadeDark, () => _http.QuickSaveRoom(_activeRoomId, (ok, m) => SetMatchHint(ok ? "战局已云端暂存，可随时续局！" : "暂存提示: " + m)));
            CreateButton("BtnLeaveMatch", topBtns.transform, "回大厅", ColCrimson, () => { _ws.Disconnect(); _activeRoomId = ""; ShowLobbyScreen(); RefreshOnlineRooms(); });

            // Boss Bark + Live Hint Strip
            var barkStrip = CreatePanel("BarkStrip", _matchScreen.transform, new Color(0.97f, 0.94f, 0.86f, 0.88f));
            Stretch(barkStrip.GetComponent<RectTransform>(), new Vector2(0.04f, 0.855f), new Vector2(0.96f, 0.905f));
            _bossBarkText = CreateLabel("BossBark", barkStrip.transform, "慢脑军师待命：点击己方兵堆 -> 绿色六边形移动 / 红色目标攻击", 19, ColCrimson, TextAnchor.MiddleLeft);
            Stretch(_bossBarkText.rectTransform, new Vector2(0.02f, 0f), new Vector2(0.55f, 1f));
            _matchHintText = CreateLabel("HintTxt", barkStrip.transform, "点击己方单位开始布阵", 18, ColInk, TextAnchor.MiddleRight);
            Stretch(_matchHintText.rectTransform, new Vector2(0.56f, 0f), new Vector2(0.98f, 1f));

            // Bottom Thumb-Friendly Mobile Combat & Spell Bar
            var botPanel = CreatePanel("MatchBottomBar", _matchScreen.transform, new Color(0.09f, 0.24f, 0.18f, 0.92f));
            Stretch(botPanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1f, 0.12f));
            var botBar = CreateHBar("CombatBtns", botPanel.transform, new Vector2(0.02f, 0.14f), new Vector2(0.98f, 0.86f), 10f);
            CreateButton("SpFire", botBar.transform, "离火焚阵(25蓝)", ColCrimson, () => _hexBoardView.SetSpellTargetMode("spell_fire_rain"));
            CreateButton("SpHeal", botBar.transform, "甘露救人(20蓝)", ColJadeMid, () => _hexBoardView.SetSpellTargetMode("spell_jade_heal"));
            CreateButton("SpThunder", botBar.transform, "九霄引雷(30蓝)", ColGold, () => SendBattleAction(new BattleActionDto { type = "cast_spell", skill_id = "spell_thunder_chain" }));
            CreateButton("BtnCurio", botBar.transform, "奇货摊暴击符(120金)", ColJadeDark, () => SendBattleAction(new BattleActionDto { type = "buy_curio", item_id = "curio_crit_scroll" }));
            CreateButton("BtnAltar", botBar.transform, "祈福祭坛(-20%血)", ColGold, () => SendBattleAction(new BattleActionDto { type = "altar_sacrifice" }));
            CreateButton("BtnEndTurn", botBar.transform, "结束回合(AI行动)", ColCrimson, () => SendBattleAction(new BattleActionDto { type = "end_turn" }));
        }

        private void BuildInfoModal(Transform parent)
        {
            _infoModal = CreatePanel("InfoModal", parent, ColOverlay);
            Stretch(_infoModal.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            var box = CreatePanel("Box", _infoModal.transform, ColParchment);
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f));
            _infoModalTitle = CreateLabel("Title", box.transform, "", 28, ColJadeDark, TextAnchor.MiddleLeft);
            Stretch(_infoModalTitle.rectTransform, new Vector2(0.04f, 0.84f), new Vector2(0.80f, 0.95f));
            var closeBtn = CreateButton("Close", box.transform, "关闭", ColCrimson, () => _infoModal.SetActive(false));
            Stretch(closeBtn.GetComponent<RectTransform>(), new Vector2(0.84f, 0.85f), new Vector2(0.96f, 0.94f));
            _infoModalBody = CreateLabel("Body", box.transform, "", 20, ColInk, TextAnchor.UpperLeft);
            Stretch(_infoModalBody.rectTransform, new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.82f));
        }

        private void BuildPveWorkshopModal(Transform parent)
        {
            _pveWorkshopModal = CreatePanel("PveWorkshopModal", parent, ColOverlay);
            Stretch(_pveWorkshopModal.GetComponent<RectTransform>(), Vector2.zero, Vector2.one);
            var box = CreatePanel("Box", _pveWorkshopModal.transform, ColParchment);
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.16f, 0.14f), new Vector2(0.84f, 0.86f));

            var ttl = CreateLabel("Title", box.transform, "自定义 PVE 战术工坊（生成 6 位分享码一键开黑）", 26, ColJadeDark, TextAnchor.MiddleLeft);
            Stretch(ttl.rectTransform, new Vector2(0.04f, 0.84f), new Vector2(0.80f, 0.95f));
            var closeBtn = CreateButton("Close", box.transform, "取消", ColCrimson, () => _pveWorkshopModal.SetActive(false));
            Stretch(closeBtn.GetComponent<RectTransform>(), new Vector2(0.84f, 0.85f), new Vector2(0.96f, 0.94f));

            _pveSliderLabel = CreateLabel("SliderSummary", box.transform, "AI 性格: feinter | 血量 1.3x | 移速 1.1x | 假动作 0.70", 21, ColCrimson, TextAnchor.MiddleLeft);
            Stretch(_pveSliderLabel.rectTransform, new Vector2(0.04f, 0.73f), new Vector2(0.96f, 0.81f));

            var persBar = CreateHBar("PersBar", box.transform, new Vector2(0.04f, 0.61f), new Vector2(0.96f, 0.71f), 10f);
            CreateButton("P1", persBar.transform, "绕背(flanker)", ColJadeDark, () => { _pvePersonality = "flanker"; UpdatePveLabel(); });
            CreateButton("P2", persBar.transform, "风筝(kiter)", ColJadeMid, () => { _pvePersonality = "kiter"; UpdatePveLabel(); });
            CreateButton("P3", persBar.transform, "断救(disruptor)", ColGold, () => { _pvePersonality = "disruptor"; UpdatePveLabel(); });
            CreateButton("P4", persBar.transform, "虚晃(feinter)", ColCrimson, () => { _pvePersonality = "feinter"; UpdatePveLabel(); });

            _hpSlider = CreateLabeledSlider(box.transform, "敌军血量倍率 [0.6 - 2.5]", 0.6f, 2.5f, 1.3f, new Vector2(0.04f, 0.48f), new Vector2(0.96f, 0.58f));
            _spdSlider = CreateLabeledSlider(box.transform, "敌军移速倍率 [0.7 - 1.5]", 0.7f, 1.5f, 1.1f, new Vector2(0.04f, 0.35f), new Vector2(0.96f, 0.45f));
            _feintSlider = CreateLabeledSlider(box.transform, "假动作破绽频率 [0.0 - 1.0]", 0.0f, 1.0f, 0.7f, new Vector2(0.04f, 0.22f), new Vector2(0.96f, 0.32f));

            var createBtn = CreateButton("BtnGenCode", box.transform, "生成 6 位分享码并回填开房框", ColJadeDark, OnClickCreateCustomTemplateFromWorkshop);
            Stretch(createBtn.GetComponent<RectTransform>(), new Vector2(0.20f, 0.06f), new Vector2(0.80f, 0.17f));
        }

        private void UpdatePveLabel()
        {
            if (_pveSliderLabel == null) return;
            _pveSliderLabel.text = $"AI 性格: {_pvePersonality} | 血量 {(_hpSlider != null ? _hpSlider.value : 1.3f):0.00}x | 移速 {(_spdSlider != null ? _spdSlider.value : 1.1f):0.00}x | 假动作 {(_feintSlider != null ? _feintSlider.value : 0.7f):0.00}";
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
            Stretch(box.GetComponent<RectTransform>(), new Vector2(0.22f, 0.22f), new Vector2(0.78f, 0.78f));

            _settlementText = CreateLabel("Summary", box.transform, "", 24, ColJadeDark, TextAnchor.MiddleCenter);
            Stretch(_settlementText.rectTransform, new Vector2(0.06f, 0.28f), new Vector2(0.94f, 0.90f));

            var bar = CreateHBar("SettleBtns", box.transform, new Vector2(0.14f, 0.08f), new Vector2(0.86f, 0.22f), 20f);
            CreateButton("BtnAgain", bar.transform, "再来一局", ColJadeDark, () => { _ws.Disconnect(); OnClickCreateMatch("pve_coop"); });
            CreateButton("BtnBack", bar.transform, "返回征战大厅", ColGold, () => { _ws.Disconnect(); _activeRoomId = ""; ShowLobbyScreen(); RefreshOnlineRooms(); });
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

        private static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
