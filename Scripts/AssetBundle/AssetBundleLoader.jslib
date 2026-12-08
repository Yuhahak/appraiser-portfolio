mergeInto(LibraryManager.library, {
    // CDN에서 다운로드하고 IndexedDB에 저장. 콜백: requestId|bundleName|...
    DownloadAndSaveBundle: function(cdnUrlPtr, bundleNamePtr, requestIdPtr) {
        const cdnUrl = UTF8ToString(cdnUrlPtr);
        const bundleName = UTF8ToString(bundleNamePtr);
        const requestId = UTF8ToString(requestIdPtr);
        const prefix = requestId + '|' + bundleName;

        if (typeof indexedDB === 'undefined') {
            if (typeof SendMessage !== 'undefined') {
                SendMessage('AssetBundleCDNLoader', 'OnDownloadError', prefix + '|IndexedDB not supported');
            }
            return;
        }

        const openRequest = indexedDB.open('AssetBundleStorage', 1);

        openRequest.onupgradeneeded = function(event) {
            const db = event.target.result;
            if (!db.objectStoreNames.contains('bundles')) {
                db.createObjectStore('bundles', { keyPath: 'name' });
            }
        };

        openRequest.onsuccess = function(event) {
            const db = event.target.result;

            fetch(cdnUrl)
                .then(function(response) {
                    if (!response.ok) {
                        throw new Error('HTTP ' + response.status + ': ' + response.statusText);
                    }
                    return response.arrayBuffer();
                })
                .then(function(arrayBuffer) {
                    const transaction = db.transaction(['bundles'], 'readwrite');
                    const store = transaction.objectStore('bundles');
                    return new Promise(function(resolve, reject) {
                        const request = store.put({
                            name: bundleName,
                            data: arrayBuffer,
                            timestamp: Date.now()
                        });
                        request.onsuccess = function() {
                            resolve(arrayBuffer.byteLength);
                        };
                        request.onerror = function(ev) {
                            reject(ev.target.error || new Error('IndexedDB put failed'));
                        };
                    });
                })
                .then(function(fileSize) {
                    if (typeof SendMessage !== 'undefined') {
                        SendMessage('AssetBundleCDNLoader', 'OnDownloadComplete', prefix + '|' + fileSize);
                    }
                })
                .catch(function(error) {
                    console.error('[AssetBundleLoader] download failed:', bundleName, error);
                    if (typeof SendMessage !== 'undefined') {
                        SendMessage('AssetBundleCDNLoader', 'OnDownloadError', prefix + '|' + (error && error.message ? error.message : 'Error'));
                    }
                });
        };

        openRequest.onerror = function(event) {
            const error = event.target.error || new Error('IndexedDB open failed');
            console.error('[AssetBundleLoader] IndexedDB open failed', error);
            if (typeof SendMessage !== 'undefined') {
                SendMessage('AssetBundleCDNLoader', 'OnDownloadError', prefix + '|IndexedDB open failed: ' + error.message);
            }
        };
    },

    // IndexedDB에서 읽어 정확한 크기만큼 _malloc 후 Unity로 포인터 전달.
    // 콜백 OnLoadComplete: requestId|bundleName|ptr|size
    LoadBundleFromStorage: function(bundleNamePtr, requestIdPtr) {
        const bundleName = UTF8ToString(bundleNamePtr);
        const requestId = UTF8ToString(requestIdPtr);
        const prefix = requestId + '|' + bundleName;

        const openRequest = indexedDB.open('AssetBundleStorage', 1);

        openRequest.onupgradeneeded = function(event) {
            const db = event.target.result;
            if (!db.objectStoreNames.contains('bundles')) {
                db.createObjectStore('bundles', { keyPath: 'name' });
            }
        };

        openRequest.onsuccess = function(event) {
            const db = event.target.result;

            if (!db.objectStoreNames.contains('bundles')) {
                if (typeof SendMessage !== 'undefined') {
                    SendMessage('AssetBundleCDNLoader', 'OnLoadError', prefix + '|Object store not found');
                }
                return;
            }

            const transaction = db.transaction(['bundles'], 'readonly');
            const store = transaction.objectStore('bundles');
            const request = store.get(bundleName);

            request.onsuccess = function() {
                if (!(request.result && request.result.data)) {
                    if (typeof SendMessage !== 'undefined') {
                        SendMessage('AssetBundleCDNLoader', 'OnLoadError', prefix + '|Bundle not found');
                    }
                    return;
                }

                const bytes = new Uint8Array(request.result.data);
                const ptr = _malloc(bytes.length);
                if (!ptr) {
                    if (typeof SendMessage !== 'undefined') {
                        SendMessage('AssetBundleCDNLoader', 'OnLoadError', prefix + '|malloc failed');
                    }
                    return;
                }

                HEAPU8.set(bytes, ptr);
                if (typeof SendMessage !== 'undefined') {
                    SendMessage('AssetBundleCDNLoader', 'OnLoadComplete', prefix + '|' + ptr + '|' + bytes.length);
                }
            };

            request.onerror = function() {
                console.error('[AssetBundleLoader] load failed:', bundleName);
                if (typeof SendMessage !== 'undefined') {
                    SendMessage('AssetBundleCDNLoader', 'OnLoadError', prefix + '|Load failed');
                }
            };
        };

        openRequest.onerror = function() {
            console.error('[AssetBundleLoader] IndexedDB open failed (load)');
            if (typeof SendMessage !== 'undefined') {
                SendMessage('AssetBundleCDNLoader', 'OnLoadError', prefix + '|IndexedDB open failed');
            }
        };
    },

    BundleFree: function(ptr) {
        if (ptr) {
            _free(ptr);
        }
    },

    CheckBundleExists: function(bundleNamePtr) {
        const bundleName = UTF8ToString(bundleNamePtr);
        const openRequest = indexedDB.open('AssetBundleStorage', 1);

        openRequest.onsuccess = function(event) {
            const db = event.target.result;
            const transaction = db.transaction(['bundles'], 'readonly');
            const store = transaction.objectStore('bundles');
            const request = store.get(bundleName);

            request.onsuccess = function() {
                const exists = request.result ? 1 : 0;
                if (typeof SendMessage !== 'undefined') {
                    SendMessage('AssetBundleCDNLoader', 'OnCheckComplete', bundleName + '|' + exists);
                }
            };

            request.onerror = function() {
                if (typeof SendMessage !== 'undefined') {
                    SendMessage('AssetBundleCDNLoader', 'OnCheckComplete', bundleName + '|0');
                }
            };
        };

        openRequest.onerror = function() {
            if (typeof SendMessage !== 'undefined') {
                SendMessage('AssetBundleCDNLoader', 'OnCheckComplete', bundleName + '|0');
            }
        };

        return 0;
    },

    DeleteBundleFromStorage: function(bundleNamePtr) {
        const bundleName = UTF8ToString(bundleNamePtr);
        const openRequest = indexedDB.open('AssetBundleStorage', 1);

        openRequest.onsuccess = function(event) {
            const db = event.target.result;
            if (!db.objectStoreNames.contains('bundles')) {
                if (typeof SendMessage !== 'undefined') {
                    SendMessage('AssetBundleCDNLoader', 'OnDeleteError', bundleName + '|Object store not found');
                }
                return;
            }

            const transaction = db.transaction(['bundles'], 'readwrite');
            const store = transaction.objectStore('bundles');
            const request = store.delete(bundleName);

            request.onsuccess = function() {
                if (typeof SendMessage !== 'undefined') {
                    SendMessage('AssetBundleCDNLoader', 'OnDeleteComplete', bundleName);
                }
            };

            request.onerror = function() {
                if (typeof SendMessage !== 'undefined') {
                    SendMessage('AssetBundleCDNLoader', 'OnDeleteError', bundleName + '|Delete failed');
                }
            };
        };

        openRequest.onerror = function() {
            if (typeof SendMessage !== 'undefined') {
                SendMessage('AssetBundleCDNLoader', 'OnDeleteError', bundleName + '|IndexedDB open failed');
            }
        };
    },

    ClearAllBundles_JS: function() {
        const deleteRequest = indexedDB.deleteDatabase('AssetBundleStorage');

        deleteRequest.onsuccess = function() {
            if (typeof SendMessage !== 'undefined') {
                SendMessage('AssetBundleCDNLoader', 'OnClearComplete', 'success');
            }
        };

        deleteRequest.onerror = function() {
            console.error('[AssetBundleLoader] IndexedDB delete failed');
            if (typeof SendMessage !== 'undefined') {
                SendMessage('AssetBundleCDNLoader', 'OnClearError', 'Delete database failed');
            }
        };
    }
});
