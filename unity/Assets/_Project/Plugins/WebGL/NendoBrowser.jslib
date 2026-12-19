// ブラウザの言語を読む（T-116、R-TECH-08）。navigator.languages の1つめ（なければ navigator.language）。
mergeInto(LibraryManager.library, {
  NendoBrowserLanguage: function () {
    var lang = "";
    try { lang = (navigator.languages && navigator.languages.length ? navigator.languages[0] : navigator.language) || ""; } catch (e) { lang = ""; }
    var size = lengthBytesUTF8(lang) + 1;
    var buf = _malloc(size);
    stringToUTF8(lang, buf, size);
    return buf;
  },
});
