mergeInto(LibraryManager.library, {
  Homm3_DetectWebPlatform: function () {
    var platform = "webgl";
    try {
      if (typeof wx !== "undefined" && wx.connectSocket) platform = "minigame_cn_unlicensed";
      else if (typeof tt !== "undefined" && tt.connectSocket) platform = "minigame_cn_unlicensed";
      else if (typeof ks !== "undefined" || typeof qq !== "undefined" || typeof my !== "undefined") platform = "minigame_cn_unlicensed";
      else if (typeof window !== "undefined" && window.Telegram && window.Telegram.WebApp) platform = "minigame_global";
      else if (typeof window !== "undefined" && (window.PokiSDK || window.CrazyGames || window.ytgame)) platform = "minigame_global";
    } catch (e) {}
    var len = lengthBytesUTF8(platform) + 1;
    var ptr = _malloc(len);
    stringToUTF8(platform, ptr, len);
    return ptr;
  },

  Homm3_WSConnect: function (urlPtr, gameObjectPtr) {
    var url = UTF8ToString(urlPtr);
    var goName = UTF8ToString(gameObjectPtr);
    if (!window.__homm3WS) window.__homm3WS = { sock: null, mini: null };
    try {
      if (typeof wx !== "undefined" && wx.connectSocket) {
        var task = wx.connectSocket({ url: url });
        window.__homm3WS.mini = task;
        task.onOpen(function () { SendMessage(goName, "OnJsWebSocketOpen", "ok"); });
        task.onMessage(function (res) { SendMessage(goName, "OnJsWebSocketMessage", String(res.data || "")); });
        task.onClose(function () { SendMessage(goName, "OnJsWebSocketClose", "closed"); });
        task.onError(function (err) { SendMessage(goName, "OnJsWebSocketError", JSON.stringify(err || {})); });
        return 1;
      }
      if (typeof tt !== "undefined" && tt.connectSocket) {
        var ttTask = tt.connectSocket({ url: url });
        window.__homm3WS.mini = ttTask;
        ttTask.onOpen(function () { SendMessage(goName, "OnJsWebSocketOpen", "ok"); });
        ttTask.onMessage(function (res) { SendMessage(goName, "OnJsWebSocketMessage", String(res.data || "")); });
        ttTask.onClose(function () { SendMessage(goName, "OnJsWebSocketClose", "closed"); });
        return 1;
      }
      var ws = new WebSocket(url);
      window.__homm3WS.sock = ws;
      ws.onopen = function () { SendMessage(goName, "OnJsWebSocketOpen", "ok"); };
      ws.onmessage = function (ev) { SendMessage(goName, "OnJsWebSocketMessage", String(ev.data || "")); };
      ws.onclose = function () { SendMessage(goName, "OnJsWebSocketClose", "closed"); };
      ws.onerror = function () { SendMessage(goName, "OnJsWebSocketError", "ws_error"); };
      return 1;
    } catch (e) {
      SendMessage(goName, "OnJsWebSocketError", String(e));
      return 0;
    }
  },

  Homm3_WSSend: function (msgPtr) {
    var msg = UTF8ToString(msgPtr);
    if (!window.__homm3WS) return 0;
    try {
      if (window.__homm3WS.mini) { window.__homm3WS.mini.send({ data: msg }); return 1; }
      if (window.__homm3WS.sock && window.__homm3WS.sock.readyState === 1) { window.__homm3WS.sock.send(msg); return 1; }
    } catch (e) {}
    return 0;
  },

  Homm3_WSClose: function () {
    if (!window.__homm3WS) return;
    try {
      if (window.__homm3WS.mini) window.__homm3WS.mini.close({});
      if (window.__homm3WS.sock) window.__homm3WS.sock.close();
    } catch (e) {}
    window.__homm3WS.mini = null;
    window.__homm3WS.sock = null;
  },

  Homm3_GetCapsuleRightMarginRatio: function () {
    try {
      var api = (typeof wx !== "undefined" && wx.getMenuButtonBoundingClientRect) ? wx :
                ((typeof tt !== "undefined" && tt.getMenuButtonBoundingClientRect) ? tt : null);
      if (!api || !api.getSystemInfoSync) return 0.0;
      var sys = api.getSystemInfoSync();
      var rect = api.getMenuButtonBoundingClientRect();
      if (sys && rect && sys.windowWidth > 0 && rect.left > 0) {
        var ratio = (sys.windowWidth - rect.left + 8) / sys.windowWidth;
        return Math.max(0.0, Math.min(0.32, ratio));
      }
    } catch (e) {}
    return 0.0;
  }
});
