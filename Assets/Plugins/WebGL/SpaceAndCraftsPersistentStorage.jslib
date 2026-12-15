mergeInto(LibraryManager.library, {
  $SAC_PersistentDataSyncLibrary: {
    ensure: function () {
  var state = Module.SpaceAndCraftsPersistentStorageSync;
  if (state) {
    return state;
  }

  state = {
    timer: 0,
    syncing: false,
    syncAgain: false,
    pendingBarrierIds: [],
    activeBarrierIds: [],
    barrierResults: Object.create(null),
    abandonedBarrierIds: Object.create(null),
    flush: null,
    schedule: null
  };
  Module.SpaceAndCraftsPersistentStorageSync = state;

  state.finishBarriers = function (ids, error) {
    for (var i = 0; i < ids.length; i++) {
      var id = ids[i];
      if (state.abandonedBarrierIds[id]) {
        delete state.abandonedBarrierIds[id];
      } else {
        state.barrierResults[id] = error ? -1 : 1;
      }
    }
  };

  state.flush = function () {
    if (state.timer) {
      clearTimeout(state.timer);
      state.timer = 0;
    }
    if (typeof FS === 'undefined' || !FS.syncfs) {
      state.finishBarriers(state.pendingBarrierIds.splice(0), new Error('FS.syncfs is unavailable'));
      return;
    }
    if (state.syncing) {
      state.syncAgain = true;
      return;
    }

    state.syncing = true;
    var activeIds = state.pendingBarrierIds.splice(0);
    state.activeBarrierIds = activeIds;
    var finish = function (error) {
      state.syncing = false;
      state.finishBarriers(activeIds, error);
      state.activeBarrierIds = [];
      if (error) {
        console.error('[Space & Crafts] IndexedDB save sync failed:', error);
      }
      if (state.syncAgain || state.pendingBarrierIds.length > 0) {
        state.syncAgain = false;
        setTimeout(state.flush, 0);
      }
    };

    try {
      FS.syncfs(false, finish);
    } catch (error) {
      finish(error);
    }
  };

  state.schedule = function () {
    if (state.timer) {
      clearTimeout(state.timer);
    }
    state.timer = setTimeout(function () {
      state.timer = 0;
      state.flush();
    }, 350);
  };

  if (typeof document !== 'undefined' && document.addEventListener) {
    document.addEventListener('visibilitychange', function () {
      if (document.visibilityState === 'hidden') {
        state.flush();
      }
    });
  }
  if (typeof window !== 'undefined' && window.addEventListener) {
    window.addEventListener('pagehide', state.flush);
  }
      return state;
    }
  },

  SAC_RequestPersistentDataSync__deps: ['$SAC_PersistentDataSyncLibrary'],
  SAC_RequestPersistentDataSync: function (immediate) {
    var state = SAC_PersistentDataSyncLibrary.ensure();
    if (immediate) {
      state.flush();
    } else {
      state.schedule();
    }
  },

  SAC_RequestPersistentDataSyncBarrier__deps: ['$SAC_PersistentDataSyncLibrary'],
  SAC_RequestPersistentDataSyncBarrier: function (requestId) {
    var state = SAC_PersistentDataSyncLibrary.ensure();
    var id = String(requestId);
    state.barrierResults[id] = 0;
    state.pendingBarrierIds.push(id);
    state.flush();
  },

  SAC_GetPersistentDataSyncBarrierResult__deps: ['$SAC_PersistentDataSyncLibrary'],
  SAC_GetPersistentDataSyncBarrierResult: function (requestId) {
    var state = SAC_PersistentDataSyncLibrary.ensure();
    var id = String(requestId);
    var result = state.barrierResults[id] || 0;
    if (result !== 0) {
      delete state.barrierResults[id];
    }
    return result;
  },

  SAC_ForgetPersistentDataSyncBarrier__deps: ['$SAC_PersistentDataSyncLibrary'],
  SAC_ForgetPersistentDataSyncBarrier: function (requestId) {
    var state = SAC_PersistentDataSyncLibrary.ensure();
    var id = String(requestId);
    delete state.barrierResults[id];

    var pendingIndex = state.pendingBarrierIds.indexOf(id);
    if (pendingIndex >= 0) {
      state.pendingBarrierIds.splice(pendingIndex, 1);
      return;
    }

    if (state.activeBarrierIds.indexOf(id) >= 0) {
      state.abandonedBarrierIds[id] = true;
    }
  }
});
