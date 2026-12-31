mergeInto(LibraryManager.library, {
  SAC_PlaytestEnabled: function () {
    return typeof window !== 'undefined' &&
      new URLSearchParams(window.location.search).get('playtest') === '1' ? 1 : 0;
  },
  SAC_PlaytestPublish: function (json) {
    if (typeof window === 'undefined' ||
        new URLSearchParams(window.location.search).get('playtest') !== '1') return;
    try {
      window.spaceAndCraftsPlaytest = JSON.parse(UTF8ToString(json));
    } catch (e) { /* Ignore malformed diagnostic data. */ }
  }
});
