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
    /// Runtime UI shell implementing Daoist jade/parchment/gold palette, 3-tier typography,
    /// safe-area layout, gamepad focus nav, and full end-to-end platform + battle controls.
    /// Keeps WebGL initial package tiny by building UGUI hierarchy cleanly in code and loading heavy art from CDN.
    /// </summary>
    public sealed class Homm3LobbyAndBattleUI : MonoBehaviour
    {
        // Daoist Q Spring Festival Palette (warm parchment + jade green + soft gold + crimson accent)
        private static readonly Color ColParchment = new Color(0.96f, 0.94f, 0.87f, 0.96f);
        private static readonly Color ColJadeDark = new Color(0.11f, 0.36f, 0.27f, 1f);
        private static readonly Color ColGoldBorder = new Color(0.84f, 0.67f, 0.28f, 1f);
        private static readonly Color ColCrimson = new Color(0.75f, 0.22f, 0.18f, 1f);
        private static readonly Color ColInk = new Color(0.15f, 0.13f, 0.11f, 1f);

        private IPlatformService _platform;
        private PlatformHttpClient _http;
        private BattleWebSocketClient _ws;
        private CombatJuiceController _juice;
        private ConsoleGamepadNavigator _gamepadNav;

        private Text _headerText;
        private Text _statusText;
        private Text _bossBarkText;
        private Text _detailText;
        private string _activeRoomId;
        private string _lastTemplateCode = "";
        private string _playerUnitId;
        private Font _builtinFont;

        private void Awake()
        {
            _platform = PlatformServiceFactory.Create();
            _http = gameObject.AddComponent<PlatformHttpClient>();
            _ws = gameObject.AddComponent<BattleWebSocketClient>();
            _juice = gameObject.AddComponent<CombatJuiceController>();
            _gamepadNav = gameObject.AddComponent<ConsoleGamepadNavigator>();
            _builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            EnsureEventSystem();
            BuildCanvasHierarchy();
        }

        private void OnEnable()
        {
            HudEventBus.OnStatusChanged += HandleStatusChanged;
            HudEventBus.OnBattleHudChanged += HandleBattleHudChanged;
            HudEventBus.OnBossBarkChanged += HandleBossBarkChanged;
            _ws.OnEnvelopeReceived += HandleBattleEnvelope;
            _ws.OnError += err => HudEventBus.EmitStatus("战局连接提示: " + err);
        }

        private void OnDisable()
        {
            HudEventBus.OnStatusChanged -= HandleStatusChanged;
            HudEventBus.OnBattleHudChanged -= HandleBattleHudChanged;
            HudEventBus.OnBossBarkChanged -= HandleBossBarkChanged;
            _ws.OnEnvelopeReceived -= HandleBattleEnvelope;
        }

        private void Start()
        {
            HudEventBus.EmitStatus($"平台底座就绪: {_platform.RuntimeBase} ({_platform.PlatformId}) | 零数值良心服校验已开启");
            SignInAndLoadCatalog();
        }

        private void SignInAndLoadCatalog()
        {
            _platform.SignIn(auth =>
            {
                if (!auth.Ok) { HudEventBus.EmitStatus("平台登录取消"); return; }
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
                        HudEventBus.EmitStatus("离线预览模式（本地平台服未启动时可先体验界面）: " + err);
                        return;
                    }
                    _playerUnitId = "hero_" + resp.player_id;
                    HudEventBus.EmitStatus($"已登录 {resp.display_name} | 免费默认玉兔灵宠已到账 | 无体力/零卖数值");
                    RefreshStoreCatalog();
                });
            });
        }

        private void RefreshStoreCatalog()
        {
            _http.FetchCatalog(_platform.PlatformId, (cat, err) =>
            {
                if (err != null || cat == null) return;
                var sb = new StringBuilder();
                sb.AppendLine($"【良心外观坊 · 平台={cat.platform} · 属性加成={cat.combat_bonus_guard}】");
                if (cat.policy != null && cat.policy.hide_real_money_iap)
                    sb.AppendLine("当前为国内无版号小游戏模式：已物理隐藏真钱内购与好友赠礼。");
                if (cat.items != null)
                {
                    for (int i = 0; i < cat.items.Length; i++)
                    {
                        var s = cat.items[i];
                        sb.AppendLine($"• {s.name}  ¥{s.price_fen / 100f:0.##}  [战力+{s.combat_bonus}] {(s.supports_trial ? "(支持1局试穿)" : "")}");
                    }
                }
                if (_detailText != null) _detailText.text = sb.ToString();
            });
        }

        private void OnClickStartTrial()
        {
            _http.StartFreeTrial("skin_hero_spring_caishen", (ok, msg) =>
            {
                HudEventBus.EmitStatus(ok ? "已开启《招财仙君》1局免费试穿（结算自动回收）" : "试穿提示: " + msg);
            });
        }

        private void OnClickQuoteGapBundle()
        {
            _http.QuoteGapBundle("bundle_spring_fortune_set", (res, err) =>
            {
                if (err != null || res == null || !res.ok)
                {
                    HudEventBus.EmitStatus("缺口礼盒报价提示: " + err);
                    return;
                }
                var q = res.quote;
                HudEventBus.EmitStatus($"Steam式8.5折缺口礼盒: 仅补买 {q.missing_items.Length} 件，折后 ¥{q.discounted_fen / 100f:0.00}（已签防错买报价单）");
            });
        }

        private void OnClickCreateCustomPveTemplate()
        {
            _http.CreatePveTemplate(new PveTemplateCreateDto
            {
                name = "新春双脑演武",
                personality = "feinter",
                hp_mult = 1.4f,
                speed_mult = 1.15f,
                spawn_rate_mult = 1.2f,
                feint_freq = 0.7f,
                enable_llm = true,
                enable_easter = true
            }, (res, err) =>
            {
                if (err != null || res == null || !res.ok)
                {
                    HudEventBus.EmitStatus("创建自定义模板提示: " + err);
                    return;
                }
                _lastTemplateCode = res.template.code;
                HudEventBus.EmitStatus($"自定义PVE模板已生成 6 位分享码: [{_lastTemplateCode}]（收益防刷封顶 {res.template.reward_cap_mult:0.##}x）");
            });
        }

        private void OnClickStartOnlineBattle()
        {
            _http.CreateRoom("pve_coop", _lastTemplateCode, (res, err) =>
            {
                if (err != null || res == null || !res.ok)
                {
                    HudEventBus.EmitStatus("建房提示: " + err);
                    return;
                }
                _activeRoomId = res.room.room_id;
                HudEventBus.EmitStatus($"建房成功 [{_activeRoomId}]，正在连接独立六边形战斗服 WSS...");
                _ws.Connect(res.battle_ws_url, res.battle_ticket);
            });
        }

        private void OnClickAttackBoss()
        {
            _juice.TriggerFeedback(JuiceTier.Medium);
            _ws.SendAction(new BattleActionDto
            {
                type = "attack",
                unit_id = _playerUnitId,
                target_id = "ai_boss_1"
            });
        }

        private void HandleBattleEnvelope(BattleMessageEnvelopeDto env)
        {
            if (env.snapshot != null)
            {
                var sn = env.snapshot;
                HudEventBus.EmitBattleHud(sn.round, sn.match_gold, sn.fever_streak);
                var sb = new StringBuilder();
                sb.AppendLine($"【六边形战棋联机房 {sn.room_id} · 第 {sn.round} 回合 · 金元宝 {sn.match_gold} · Fever {sn.fever_streak}/5】");
                if (sn.units != null)
                {
                    for (int i = 0; i < sn.units.Length; i++)
                    {
                        var u = sn.units[i];
                        sb.AppendLine($"[{(u.team == 1 ? "我方" : "敌方")}] {u.name} ({u.element}) ({u.q},{u.r}) HP {u.hp}/{u.max_hp}");
                    }
                }
                if (_detailText != null) _detailText.text = sb.ToString();
            }
            if (env.directive != null && !string.IsNullOrEmpty(env.directive.boss_bark))
            {
                HudEventBus.EmitBossBark($"慢脑军师({env.directive.source}): 「{env.directive.boss_bark}」");
            }
        }

        private void HandleStatusChanged(string msg)
        {
            if (_statusText != null) _statusText.text = msg;
        }

        private void HandleBattleHudChanged(int round, int gold, int fever)
        {
            if (_headerText != null)
                _headerText.text = $"仙境英雄志 · 第{round}回合 · 局内金元宝 {gold} · 接力狂潮 {fever}/5";
        }

        private void HandleBossBarkChanged(string bark)
        {
            if (_bossBarkText != null) _bossBarkText.text = bark;
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("Homm3HudCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            var safeRt = safeGo.AddComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            safeGo.AddComponent<SafeAreaFitter>();

            // Background parchment card
            var panel = CreatePanel("MainCard", safeGo.transform, ColParchment);
            var panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.05f, 0.06f);
            panelRt.anchorMax = new Vector2(0.95f, 0.94f);
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;

            // Tier-1 Title (34px)
            _headerText = CreateLabel("HeaderTitle", panel.transform, "仙境英雄志 · 道家Q版春节联机战棋", 34, ColJadeDark, TextAnchor.MiddleLeft);
            SetRect(_headerText.rectTransform, new Vector2(0.03f, 0.86f), new Vector2(0.97f, 0.96f));

            // Tier-2 Status & Boss Bark (24px)
            _statusText = CreateLabel("StatusBanner", panel.transform, "正在连接平台服...", 24, ColCrimson, TextAnchor.MiddleLeft);
            SetRect(_statusText.rectTransform, new Vector2(0.03f, 0.77f), new Vector2(0.97f, 0.85f));

            _bossBarkText = CreateLabel("BossBark", panel.transform, "双脑拟人PVE军师待命中（20Hz快脑 + 免费大模型热换慢脑）", 22, ColInk, TextAnchor.MiddleLeft);
            SetRect(_bossBarkText.rectTransform, new Vector2(0.03f, 0.70f), new Vector2(0.97f, 0.76f));

            // Tier-3 Body Detail Area (20px)
            _detailText = CreateLabel("DetailBody", panel.transform, "支持 PC/桌面 · 原生移动/鸿蒙 · WebGL小游戏 · 主机手柄焦点导航", 20, ColInk, TextAnchor.UpperLeft);
            SetRect(_detailText.rectTransform, new Vector2(0.03f, 0.20f), new Vector2(0.97f, 0.68f));

            // Action button bar (gamepad focus navigable!)
            var barGo = new GameObject("ActionBar");
            barGo.transform.SetParent(panel.transform, false);
            var barRt = barGo.AddComponent<RectTransform>();
            SetRect(barRt, new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.16f));
            var hlg = barGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            var btnBattle = CreateButton("BtnBattle", barGo.transform, "建房联机战棋", ColJadeDark, OnClickStartOnlineBattle);
            CreateButton("BtnAttack", barGo.transform, "攻击Boss(含顿帧震屏)", ColCrimson, OnClickAttackBoss);
            CreateButton("BtnTrial", barGo.transform, "1局免费试穿", ColJadeDark, OnClickStartTrial);
            CreateButton("BtnBundle", barGo.transform, "8.5折缺口礼盒", ColGoldBorder, OnClickQuoteGapBundle);
            CreateButton("BtnTemplate", barGo.transform, "生成6位PVE模板码", ColJadeDark, OnClickCreateCustomPveTemplate);

            _gamepadNav.SetDefaultFocus(btnBattle);
        }

        private GameObject CreatePanel(string name, Transform parent, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            return go;
        }

        private Text CreateLabel(string name, Transform parent, string text, int fontSize, Color col, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _builtinFont;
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

            var txt = CreateLabel("Label", go.transform, label, 22, Color.white, TextAnchor.MiddleCenter);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one);
            return btn;
        }

        private static void SetRect(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
