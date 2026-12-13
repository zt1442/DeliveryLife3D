// Delivery Life 3D — WebGL save persistence (reconstruction v1.1).
// Unity mounts Application.persistentDataPath on IDBFS (IndexedDB).
// File writes land in the in-memory mount; FS.syncfs(false, cb)
// flushes them to IndexedDB so progress survives reload / tab close
// even when the page never unloads cleanly. Called from
// SaveService.FlushToDisk() after every save.
mergeInto(LibraryManager.library, {
  DeliveryLifeSyncSave: function () {
    try {
      if (typeof FS !== 'undefined' && FS.syncfs) {
        FS.syncfs(false, function (err) {
          if (err) console.warn('[DeliveryLife] IndexedDB sync failed', err);
        });
      }
    } catch (e) {
      console.warn('[DeliveryLife] IndexedDB sync exception', e);
    }
  }
});
