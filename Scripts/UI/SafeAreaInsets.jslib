mergeInto(LibraryManager.library, {
  /**
   * Toss/AIT WebGL: window.AppsInToss.SafeAreaInsets (또는 TossSafeAreaInsets) → UTF8 JSON 포인터.
   * C# 이 FreeSafeAreaInsetsBuffer 로 해제한다. ($ 커스텀 헬퍼 없이 인라인만 사용)
   */
  GetSafeAreaInsets: function () {
    var top = 0, bottom = 0, left = 0, right = 0;
    var windowWidth = 0, windowHeight = 0;

    try {
      if (typeof window !== "undefined") {
        windowWidth = window.innerWidth || 0;
        windowHeight = window.innerHeight || 0;

        var src = null;
        if (window.AppsInToss && window.AppsInToss.SafeAreaInsets)
          src = window.AppsInToss.SafeAreaInsets;
        else if (window.TossSafeAreaInsets)
          src = window.TossSafeAreaInsets;

        if (src) {
          var values = typeof src.get === "function" ? src.get() : src;
          if (values) {
            top = Number(values.top) || 0;
            bottom = Number(values.bottom) || 0;
            left = Number(values.left) || 0;
            right = Number(values.right) || 0;
            if (values.windowWidth) windowWidth = Number(values.windowWidth) || windowWidth;
            if (values.windowHeight) windowHeight = Number(values.windowHeight) || windowHeight;
          }
        }
      }
    } catch (e) {
      // bridge 미주입 빌드 — zero insets
    }

    var json =
      '{"top":' + top +
      ',"bottom":' + bottom +
      ',"left":' + left +
      ',"right":' + right +
      ',"windowWidth":' + windowWidth +
      ',"windowHeight":' + windowHeight +
      '}';

    var length = lengthBytesUTF8(json) + 1;
    var ptr = _malloc(length);
    stringToUTF8(json, ptr, length);
    return ptr;
  },

  FreeSafeAreaInsetsBuffer: function (ptr) {
    if (ptr) _free(ptr);
  },

  SubscribeSafeArea: function (gameObjectNamePtr) {
    var gameObjectName = UTF8ToString(gameObjectNamePtr);
    if (!gameObjectName) return;

    function buildJson() {
      var top = 0, bottom = 0, left = 0, right = 0;
      var windowWidth = 0, windowHeight = 0;

      try {
        if (typeof window !== "undefined") {
          windowWidth = window.innerWidth || 0;
          windowHeight = window.innerHeight || 0;

          var src = null;
          if (window.AppsInToss && window.AppsInToss.SafeAreaInsets)
            src = window.AppsInToss.SafeAreaInsets;
          else if (window.TossSafeAreaInsets)
            src = window.TossSafeAreaInsets;

          if (src) {
            var values = typeof src.get === "function" ? src.get() : src;
            if (values) {
              top = Number(values.top) || 0;
              bottom = Number(values.bottom) || 0;
              left = Number(values.left) || 0;
              right = Number(values.right) || 0;
              if (values.windowWidth) windowWidth = Number(values.windowWidth) || windowWidth;
              if (values.windowHeight) windowHeight = Number(values.windowHeight) || windowHeight;
            }
          }
        }
      } catch (e) {}

      return (
        '{"top":' + top +
        ',"bottom":' + bottom +
        ',"left":' + left +
        ',"right":' + right +
        ',"windowWidth":' + windowWidth +
        ',"windowHeight":' + windowHeight +
        '}'
      );
    }

    function notify() {
      try {
        if (typeof SendMessage === "function")
          SendMessage(gameObjectName, "OnSafeAreaChanged", buildJson());
      } catch (e) {}
    }

    if (typeof window === "undefined") return;

    if (!window.__TLC_SafeAreaListeners)
      window.__TLC_SafeAreaListeners = {};

    // 동일 GO 재구독 시 이전 리스너 제거
    var prev = window.__TLC_SafeAreaListeners[gameObjectName];
    if (prev) {
      window.removeEventListener("resize", prev.onResize);
      if (prev.unsubscribe) {
        try { prev.unsubscribe(); } catch (e) {}
      }
    }

    var onResize = function () { notify(); };
    window.addEventListener("resize", onResize);

    var unsubscribe = null;
    try {
      var src = null;
      if (window.AppsInToss && window.AppsInToss.SafeAreaInsets)
        src = window.AppsInToss.SafeAreaInsets;
      else if (window.TossSafeAreaInsets)
        src = window.TossSafeAreaInsets;

      if (src) {
        if (typeof src.subscribe === "function")
          unsubscribe = src.subscribe(notify);
        else if (typeof src.onChange === "function")
          unsubscribe = src.onChange(notify);
        else if (typeof src.addEventListener === "function") {
          src.addEventListener("change", notify);
          unsubscribe = function () {
            src.removeEventListener("change", notify);
          };
        }
      }
    } catch (e) {}

    window.__TLC_SafeAreaListeners[gameObjectName] = {
      onResize: onResize,
      unsubscribe: unsubscribe
    };

    notify();
  }
});
