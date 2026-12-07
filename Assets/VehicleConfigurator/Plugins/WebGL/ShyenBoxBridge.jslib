// ════════════════════════════════════════════════════════════════════════════════════════════
//  SHYEN BOX Vehicle Configurator — by AppFan Media
//  Copyright (C) 2026 AppFan Media
//
//  This program is free software: you can redistribute it and/or modify it under the terms of the
//  GNU General Public License version 3, with the additional terms and the Unity exception in
//  NOTICE.md (GPLv3 section 7). It is distributed WITHOUT ANY WARRANTY. See the GNU General Public
//  License (LICENSE) for details, or <https://www.gnu.org/licenses/>.
//
//  Additional terms: keep this notice and the in-app "Powered by SHYEN BOX · AppFan Media" credit,
//  mark modified versions, and do not use the SHYEN BOX or AppFan Media names for your own product.
//  Closed-source or attribution-free use needs a commercial licence from AppFan Media.
// ════════════════════════════════════════════════════════════════════════════════════════════

// SHYEN BOX configurator <-> web page bridge (WebGL only).
mergeInto(LibraryManager.library, {

  SB_Speak: function (textPtr) {
    try {
      if (!window.speechSynthesis) return;
      window.speechSynthesis.cancel();
      var u = new SpeechSynthesisUtterance(UTF8ToString(textPtr));
      u.rate = 1.0; u.pitch = 1.0;
      var voices = window.speechSynthesis.getVoices() || [];
      var pick = voices.find(function (v) { return /en(-|_)(GB|US)/i.test(v.lang) && /Natural|Google|Neural|Samantha|Daniel/i.test(v.name); })
              || voices.find(function (v) { return /^en/i.test(v.lang); });
      if (pick) u.voice = pick;
      window.speechSynthesis.speak(u);
    } catch (e) { }
  },

  SB_StopSpeech: function () {
    try { if (window.speechSynthesis) window.speechSynthesis.cancel(); } catch (e) { }
  },

  SB_DownloadFile: function (data, length, fileNamePtr, mimePtr) {
    var bytes = new Uint8Array(HEAPU8.buffer, data, length).slice();
    var blob = new Blob([bytes], { type: UTF8ToString(mimePtr) });
    var link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = UTF8ToString(fileNamePtr);
    link.style.display = 'none';
    document.body.appendChild(link);
    link.click();
    setTimeout(function () { URL.revokeObjectURL(link.href); link.remove(); }, 1500);
  },

  SB_GetUrlHash: function () {
    var s = (window.location.hash || '').replace(/^#/, '');
    var size = lengthBytesUTF8(s) + 1;
    var buffer = _malloc(size);
    stringToUTF8(s, buffer, size);
    return buffer;
  },

  SB_SetUrlHash: function (hashPtr) {
    try { history.replaceState(null, '', '#' + UTF8ToString(hashPtr)); } catch (e) { }
  },

  SB_GetPageUrl: function () {
    var s = window.location.href;
    var size = lengthBytesUTF8(s) + 1;
    var buffer = _malloc(size);
    stringToUTF8(s, buffer, size);
    return buffer;
  },

  SB_CopyToClipboard: function (textPtr) {
    var text = UTF8ToString(textPtr);
    if (navigator.clipboard && window.isSecureContext) {
      navigator.clipboard.writeText(text).catch(function () { });
      return;
    }
    var area = document.createElement('textarea');
    area.value = text;
    area.style.position = 'fixed';
    area.style.opacity = '0';
    document.body.appendChild(area);
    area.select();
    try { document.execCommand('copy'); } catch (e) { }
    area.remove();
  },

  SB_PostEvent: function (typePtr, jsonPtr) {
    var type = UTF8ToString(typePtr);
    var payload = null;
    try { payload = JSON.parse(UTF8ToString(jsonPtr)); } catch (e) { payload = UTF8ToString(jsonPtr); }
    window.dispatchEvent(new CustomEvent('shyenbox', { detail: { type: type, payload: payload } }));
  },

  SB_SignalReady: function () {
    window.dispatchEvent(new CustomEvent('shyenbox', { detail: { type: 'ready', payload: null } }));
  },

  SB_IsMobile: function () {
    return /Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent) ? 1 : 0;
  }
});
