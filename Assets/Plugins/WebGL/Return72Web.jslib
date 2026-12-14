// Đăng nhập Google/Facebook khi chơi trên trình duyệt (itch.io, cả trên điện thoại).
// Game nằm trong iframe nên trang đăng nhập phải mở ở tab mới. Nếu trình duyệt chặn tab mới
// (vì lần chạm đã hết hiệu lực), lần chạm kế tiếp lên màn hình sẽ mở tab.
mergeInto(LibraryManager.library, {
  R72_OpenPopup: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    var w = null;
    try { w = window.open(url, '_blank'); } catch (e) { w = null; }
    if (w) return 1;
    var open = function () {
      document.removeEventListener('pointerup', open, true);
      document.removeEventListener('touchend', open, true);
      try { window.open(url, '_blank'); } catch (e) {}
    };
    document.addEventListener('pointerup', open, true);
    document.addEventListener('touchend', open, true);
    return 0;
  },
  // Gói com.unity.dt.app-ui (đi kèm Unity AI Assistant) có thư viện WebGL biên dịch bằng Emscripten cũ, gọi 2 hàm emval
  // mà Emscripten 4.x của Unity 6.6 đã bỏ. Viết lại 2 hàm đó theo bản cũ để bản web ghép (link) được.
  _emval_take_value__deps: ['$Emval', '$requireRegisteredType'],
  _emval_take_value: function (type, arg) {
    type = requireRegisteredType(type, '_emval_take_value');
    var v = type.readValueFromPointer(arg);
    return Emval.toHandle(v);
  },
  _emval_as__deps: ['$Emval', '$requireRegisteredType'],
  _emval_as: function (handle, returnType, destructorsRef) {
    handle = Emval.toValue(handle);
    returnType = requireRegisteredType(returnType, 'emval::as');
    var destructors = [];
    var rd = Emval.toHandle(destructors);
    HEAPU32[destructorsRef >> 2] = rd;
    return returnType.toWireType(destructors, handle);
  },
  // "Hỏi Saly": ô nhập HTML đặt đè lên canvas. Dùng ô HTML (không dùng ô chữ của Unity) để bộ gõ tiếng Việt
  // (Telex/VNI, bàn phím điện thoại) hoạt động đúng. Game hỏi R72_SalyInputPoll mỗi khung để lấy câu đã gửi.
  R72_SalyInputOpen: function (placeholderPtr, leftPct, topPct, widthPct) {
    var ph = UTF8ToString(placeholderPtr);
    var box = document.getElementById('r72-saly-input');
    if (!box) {
      box = document.createElement('div');
      box.id = 'r72-saly-input';
      box.style.cssText = 'position:fixed;z-index:9999;display:flex;gap:6px;box-sizing:border-box;';
      var inp = document.createElement('input');
      inp.type = 'text'; inp.maxLength = 300; inp.autocomplete = 'off'; inp.enterKeyHint = 'send';
      inp.style.cssText = 'flex:1;min-width:0;font:16px Arial,Helvetica,sans-serif;padding:9px 12px;border-radius:4px;' +
        'border:2px solid #b8955a;background:#1d1a14;color:#efe6cf;outline:none;';
      var btn = document.createElement('button');
      btn.textContent = 'HỎI';
      btn.style.cssText = 'font:bold 15px Arial,Helvetica,sans-serif;padding:0 16px;border-radius:4px;border:2px solid #b8955a;' +
        'background:#5b4a28;color:#f6d98f;cursor:pointer;';
      var send = function () {
        var v = inp.value.trim();
        if (v.length) { window.__r72SalySent = v; inp.value = ''; }
      };
      btn.addEventListener('click', send);
      inp.addEventListener('keydown', function (e) {
        e.stopPropagation();
        if (e.key === 'Enter' && !e.isComposing) { e.preventDefault(); send(); }
        if (e.key === 'Escape') { window.__r72SalySent = '\u001b'; }
      });
      inp.addEventListener('keyup', function (e) { e.stopPropagation(); });
      inp.addEventListener('keypress', function (e) { e.stopPropagation(); });
      box.appendChild(inp); box.appendChild(btn);
      document.body.appendChild(box);
    }
    var cv = document.querySelector('canvas');
    var r = cv ? cv.getBoundingClientRect() : { left: 0, top: 0, width: window.innerWidth, height: window.innerHeight };
    box.style.left = (r.left + r.width * leftPct) + 'px';
    box.style.width = (r.width * widthPct) + 'px';
    box.style.top = (r.top + r.height * topPct) + 'px';
    box.style.display = 'flex';
    var i = box.querySelector('input');
    i.placeholder = ph;
    setTimeout(function () { try { i.focus(); } catch (e) {} }, 30);
  },
  R72_SalyInputClose: function () {
    var box = document.getElementById('r72-saly-input');
    if (box) { box.style.display = 'none'; var i = box.querySelector('input'); if (i) i.blur(); }
    window.__r72SalySent = null;
  },
  R72_SalyInputPoll: function () {
    var s = window.__r72SalySent;
    if (!s) return null;
    window.__r72SalySent = null;
    var len = lengthBytesUTF8(s) + 1;
    var buf = _malloc(len);
    stringToUTF8(s, buf, len);
    return buf;
  },
  R72_PageBaseUrl: function () {
    var s = location.href.split('#')[0].split('?')[0];
    s = s.substring(0, s.lastIndexOf('/') + 1);
    var len = lengthBytesUTF8(s) + 1;
    var buf = _malloc(len);
    stringToUTF8(s, buf, len);
    return buf;
  }
});
