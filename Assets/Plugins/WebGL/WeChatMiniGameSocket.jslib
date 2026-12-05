var GameWeChatSocket_openCallback = 0;
var GameWeChatSocket_messageCallback = 0;
var GameWeChatSocket_closeCallback = 0;
var GameWeChatSocket_errorCallback = 0;
var GameWeChatSocket_tasks = {};

function GameWeChatSocket_allocString(value) {
  var text = value || "";
  var encodedLength = lengthBytesUTF8(text);
  var buffer = _malloc(encodedLength + 1);
  stringToUTF8(text, buffer, encodedLength + 1);
  return buffer;
}

function GameWeChatSocket_emitError(id, message) {
  if (!GameWeChatSocket_errorCallback) {
    return;
  }

  var buffer = GameWeChatSocket_allocString(message);
  {{{ makeDynCall('vii', 'GameWeChatSocket_errorCallback') }}}(id, buffer);
  _free(buffer);
}

mergeInto(LibraryManager.library, {
  GameWeChatSocket_SetOpenCallback: function (callback) {
    GameWeChatSocket_openCallback = callback;
  },

  GameWeChatSocket_SetMessageCallback: function (callback) {
    GameWeChatSocket_messageCallback = callback;
  },

  GameWeChatSocket_SetCloseCallback: function (callback) {
    GameWeChatSocket_closeCallback = callback;
  },

  GameWeChatSocket_SetErrorCallback: function (callback) {
    GameWeChatSocket_errorCallback = callback;
  },

  GameWeChatSocket_Connect: function (id, urlPtr) {
    if (GameWeChatSocket_tasks[id]) {
      try {
        GameWeChatSocket_tasks[id].close({ code: 1000, reason: "replaced" });
      } catch (ignored) {
      }
      delete GameWeChatSocket_tasks[id];
    }

    if (typeof wx === "undefined" || !wx.connectSocket) {
      GameWeChatSocket_emitError(id, "wx.connectSocket is unavailable.");
      return;
    }

    var task = wx.connectSocket({ url: UTF8ToString(urlPtr) });
    if (!task) {
      GameWeChatSocket_emitError(id, "wx.connectSocket did not return a SocketTask.");
      return;
    }

    GameWeChatSocket_tasks[id] = task;
    task.onOpen(function () {
      if (GameWeChatSocket_openCallback) {
        {{{ makeDynCall('vi', 'GameWeChatSocket_openCallback') }}}(id);
      }
    });
    task.onMessage(function (res) {
      if (!GameWeChatSocket_messageCallback || !res) {
        return;
      }

      var data = res.data;
      var buffer = 0;
      var length = 0;
      if (typeof data === "string") {
        length = lengthBytesUTF8(data);
        buffer = _malloc(length + 1);
        stringToUTF8(data, buffer, length + 1);
      } else {
        var view = new Uint8Array(data);
        length = view.length;
        buffer = _malloc(length);
        HEAPU8.set(view, buffer);
      }

      {{{ makeDynCall('viii', 'GameWeChatSocket_messageCallback') }}}(id, buffer, length);
      _free(buffer);
    });
    task.onClose(function (res) {
      delete GameWeChatSocket_tasks[id];
      if (!GameWeChatSocket_closeCallback) {
        return;
      }

      var reason = GameWeChatSocket_allocString(res && res.reason);
      var code = res && res.code ? res.code : 0;
      {{{ makeDynCall('viii', 'GameWeChatSocket_closeCallback') }}}(id, code, reason);
      _free(reason);
    });
    task.onError(function (res) {
      var message = res && res.errMsg ? res.errMsg : "wx.connectSocket error";
      GameWeChatSocket_emitError(id, message);
    });
  },

  GameWeChatSocket_Send: function (id, dataPtr, length) {
    var task = GameWeChatSocket_tasks[id];
    if (!task) {
      GameWeChatSocket_emitError(id, "wx SocketTask is not open.");
      return;
    }

    var copy = new Uint8Array(length);
    if (length > 0) {
      copy.set(HEAPU8.subarray(dataPtr, dataPtr + length));
    }

    task.send({ data: copy.buffer });
  },

  GameWeChatSocket_Close: function (id, code, reasonPtr) {
    var task = GameWeChatSocket_tasks[id];
    if (!task) {
      return;
    }

    delete GameWeChatSocket_tasks[id];
    task.close({ code: code, reason: UTF8ToString(reasonPtr) });
  }
});
