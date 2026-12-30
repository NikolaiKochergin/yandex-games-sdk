var yandexGamesLibrary = {
    $yandexGames: {
        isInitialized: false,
        sdk: undefined,
        playerAccount: undefined,
        pauseCallbackPtr: undefined,
        paused: false,
        selecting: false,
        playerVersion: 0,
        reviewRequested: false,
        watchPlatform: function (callback) {
            var _a, _b, _c;
            (_a = yandexGames.detachPlatform) === null || _a === void 0 ? void 0 : _a.call(yandexGames);
            if (!callback)
                return;
            var sdk = yandexGames.sdk;
            var names = sdk.EVENTS;
            if (!names)
                return;
            var cleanup = [];
            var listen = function (name, kind) {
                if (!name)
                    return;
                var handler = function () {
                    if (kind !== 2) {
                        ++yandexGames.playerVersion;
                        yandexGames.selecting = true;
                    }
                    {{{ makeDynCall('vi', 'callback') }}}(kind);
                };
                // Versions of the SDK expose either onEvent or on/off for named events.
                var bus = sdk;
                var release = typeof bus.on === 'function' ? bus.on(name, handler)
                    : sdk.onEvent(name, handler);
                cleanup.push(typeof release === 'function' ? function () { return release(); } : function () { var _a; return (_a = bus.off) === null || _a === void 0 ? void 0 : _a.call(bus, name, handler); });
            };
            yandexGames.detachPlatform = function () {
                yandexGames.detachPlatform = undefined;
                cleanup.forEach(function (remove) { return remove(); });
            };
            try {
                listen(names.ACCOUNT_SELECTION_DIALOG_OPENED, 0);
                listen(names.ACCOUNT_SELECTION_DIALOG_CLOSED, 1);
                if ((_c = (_b = sdk.deviceInfo) === null || _b === void 0 ? void 0 : _b.isTV) === null || _c === void 0 ? void 0 : _c.call(_b))
                    listen(names.HISTORY_BACK, 2);
            }
            catch (error) {
                yandexGames.detachPlatform();
                console.error('Platform events unavailable.', error);
            }
        },
        gameInfo: function (game) {
            var appIDString = String(game.appID);
            var n = Number(appIDString);
            // Avoid TypeScript's module-level __assign helper, which is not emitted into WebGL.
            return { title: game.title, url: game.url, coverURL: game.coverURL, iconURL: game.iconURL, appIDString: appIDString, appID: Number.isInteger(n) && n > 0 && n <= 2147483647 ? n : 0 };
        },
        playerRequest: function (id, reply, run, timeoutMs, onTimeout) {
            var version = yandexGames.playerVersion;
            var checkPlayer = function () {
                if (yandexGames.selecting || version !== yandexGames.playerVersion)
                    throw Error('Player changed or selection in progress.');
            };
            yandexGames.request(id, reply, function (active) {
                checkPlayer();
                return run(function () { checkPlayer(); return active(); }).then(function (result) {
                    checkPlayer();
                    return result;
                });
            }, timeoutMs, onTimeout);
        },
        // Each one-shot response crosses the WebAssembly boundary exactly once.
        request: function (id, callbackPtr, run, timeoutMs, onTimeout) {
            if (timeoutMs === void 0) { timeoutMs = 15000; }
            var pending = true;
            var finish = function (failed, text) {
                if (!pending)
                    return;
                pending = false;
                clearTimeout(timer);
                var ptr = yandexGames.allocateUnmanagedString(text);
                try {
                    {{{ makeDynCall('viii', 'callbackPtr') }}}(id, failed, ptr);
                }
                finally {
                    _free(ptr);
                }
            };
            var timer = setTimeout(function () {
                try {
                    onTimeout === null || onTimeout === void 0 ? void 0 : onTimeout();
                }
                finally {
                    finish(1, 'SDK request timed out.');
                }
            }, timeoutMs);
            Promise.resolve().then(function () { return run(function () { return pending; }); })
                .then(function (value) { return JSON.stringify(value === undefined ? null : value); })
                .then(function (text) { return finish(0, text); }, function (error) {
                var message = error && (error.message || error.code);
                finish(1, String(message || error || 'SDK request failed.'));
            });
        },
        loadSdk: function (active) {
            if (yandexGames.sdk)
                return Promise.resolve(yandexGames.sdk);
            var init = function () { return YaGames.init(); };
            if (typeof YaGames !== 'undefined')
                return init();
            return new Promise(function (resolve, reject) {
                var script = document.createElement('script');
                script.src = '/sdk.js';
                script.onload = function () {
                    if (active())
                        resolve();
                    else
                        script.remove();
                };
                script.onerror = function () {
                    script.remove();
                    reject(new Error('Failed to load /sdk.js'));
                };
                document.head.appendChild(script);
            }).then(init);
        },
        yandexGamesSdkInitialize: function (id, callbackPtr) {
            yandexGames.request(id, callbackPtr, function (active) {
                if (yandexGames.isInitialized)
                    return Promise.resolve();
                return yandexGames.loadSdk(active).then(function (sdk) {
                    if (!active())
                        return;
                    if (!yandexGames.sdk) {
                        var pause = function () {
                            yandexGames.paused = true;
                            if (yandexGames.pauseCallbackPtr !== undefined)
                                {{{ makeDynCall('vi', 'yandexGames.pauseCallbackPtr') }}}(true);
                        };
                        var resume = function () {
                            yandexGames.paused = false;
                            if (yandexGames.pauseCallbackPtr !== undefined)
                                {{{ makeDynCall('vi', 'yandexGames.pauseCallbackPtr') }}}(false);
                        };
                        sdk.on('game_api_pause', pause);
                        try {
                            sdk.on('game_api_resume', resume);
                        }
                        catch (error) {
                            sdk.off('game_api_pause', pause);
                            throw error;
                        }
                        yandexGames.sdk = sdk;
                    }
                    return sdk.getPlayer().then(function (player) {
                        if (!active())
                            return;
                        if (!player || typeof player.isAuthorized !== 'function')
                            throw new Error('SDK returned an invalid player.');
                        yandexGames.playerAccount = player;
                        yandexGames.isInitialized = true;
                    });
                });
            });
        },
        gameReady: function () {
            yandexGames.sdk.features.LoadingAPI.ready();
        },
        gameStart: function () {
            yandexGames.sdk.features.GameplayAPI.start();
        },
        gameStop: function () {
            yandexGames.sdk.features.GameplayAPI.stop();
        },
        playerAccountGetProfileData: function (pictureSize) {
            var sdk = yandexGames.sdk;
            var player = yandexGames.playerAccount;
            var version = yandexGames.playerVersion;
            if (yandexGames.selecting)
                throw Error('Player selection in progress.');
            var ids = player.isAuthorized()
                ? Promise.resolve().then(function () { return sdk.isAvailableMethod('player.getIDsPerGame'); })
                    .then(function (available) { return available ? player.getIDsPerGame() : []; })
                    .catch(function () { return []; })
                : Promise.resolve([]);
            // The signed response may contain only a signature. Read the profile from
            // the active Player, never replace it with an older concurrent response.
            return Promise.all([sdk.getPlayer({ signed: true }), ids]).then(function (_a) {
                var signed = _a[0], userIDsPerGame = _a[1];
                if (version !== yandexGames.playerVersion || player !== yandexGames.playerAccount)
                    throw new Error('Player changed during profile request.');
                return {
                    uniqueID: player.getUniqueID(),
                    name: player.getName(),
                    profilePicture: player.getPhoto(pictureSize),
                    payingStatus: player.getPayingStatus(),
                    userIDsPerGame: userIDsPerGame,
                    signature: signed.signature,
                };
            });
        },
        // Values have already been copied out of the temporary WebAssembly buffers.
        execute: function (op, value, option, active) {
            var sdk = yandexGames.sdk;
            var player = yandexGames.playerAccount;
            var parse = function (input, limit) {
                if (lengthBytesUTF8(input) > limit)
                    throw Error('Payload exceeds SDK size limit.');
                var obj = JSON.parse(input);
                if (!obj || Array.isArray(obj) || typeof obj !== 'object')
                    throw Error('Expected a JSON object.');
                return obj;
            };
            var map = function (input) {
                var _a = JSON.parse(input), keys = _a.keys, values = _a.values;
                if (!Array.isArray(keys) || !Array.isArray(values) || keys.length !== values.length)
                    throw Error('Invalid keys or values.');
                var result = Object.create(null);
                keys.forEach(function (key, index) {
                    if (!key || typeof key !== 'string')
                        throw Error('Invalid key.');
                    result[key] = values[index];
                });
                return result;
            };
            var pairs = function (data, json) {
                if (json === void 0) { json = false; }
                var keys = Object.keys(data);
                return { keys: keys, values: keys.map(function (k) { return json ? JSON.stringify(data[k]) : data[k]; }) };
            };
            var selection = function () {
                var keys = JSON.parse(value).keys;
                if (!Array.isArray(keys))
                    throw Error('Invalid selection.');
                return keys.length ? keys : undefined;
            };
            switch (op) {
                case 'SessionInit': return yandexGames.initSessions(value, option, active);
                case 'SessionCommit': {
                    // HTML5 commit takes the game object directly. The SDK supplies the id and timestamp.
                    var payload_1 = option === 'map' ? map(value) : parse(value, 200 * 1024);
                    if (option === 'map') {
                        if (Object.keys(payload_1).some(function (key) { return typeof payload_1[key] !== 'string'; }))
                            throw Error('Expected string payload values.');
                        if (lengthBytesUTF8(JSON.stringify(payload_1)) > 200 * 1024)
                            throw Error('Payload exceeds SDK size limit.');
                    }
                    var sessions = sdk.multiplayer.sessions;
                    return Promise.resolve(sessions.commit(payload_1));
                }
                case 'SessionPush': {
                    var meta_1 = JSON.parse(value);
                    if (!['meta1', 'meta2', 'meta3'].some(function (key) { return Number.isFinite(meta_1[key]); }))
                        throw Error('Session metadata required.');
                    return Promise.resolve(sdk.multiplayer.sessions.push(meta_1)).then(function (result) {
                        if (result && (result.status === 'error' || result.error))
                            throw Error(result.error && result.error.message || 'Session upload failed.');
                        return { status: result && result.status || 'ok', rawJson: JSON.stringify(result !== null && result !== void 0 ? result : null) };
                    });
                }
                case 'RefreshPlayer': {
                    var version_1 = yandexGames.playerVersion;
                    return sdk.getPlayer().then(function (account) {
                        if (!active() || version_1 !== yandexGames.playerVersion)
                            throw Error('Player changed.');
                        if (!account || typeof account.isAuthorized !== 'function')
                            throw Error('Invalid player.');
                        yandexGames.playerAccount = account;
                        yandexGames.selecting = false;
                    });
                }
                case 'Authorize':
                    var beforeAuth_1 = yandexGames.playerVersion;
                    if (player.isAuthorized())
                        return Promise.resolve(false);
                    return sdk.auth.openAuthDialog().then(function () { return sdk.getPlayer(); }).then(function (account) {
                        if (!account.isAuthorized())
                            throw Error('Authorization cancelled.');
                        if (active() && beforeAuth_1 === yandexGames.playerVersion)
                            yandexGames.playerAccount = account;
                        return true;
                    });
                case 'Save': return player.setData(parse(value, 200 * 1024), option === 'flush');
                case 'Load': return player.getData();
                case 'Keys': return player.getData(selection()).then(function (data) { return pairs(data, true); });
                case 'SetStats':
                case 'Increment': {
                    var stats = map(value);
                    if (lengthBytesUTF8(JSON.stringify(stats)) > 10 * 1024)
                        throw Error('Stats exceed 10 KB.');
                    return op === 'SetStats' ? player.setStats(stats) :
                        player.incrementStats(stats).then(function (result) { return pairs(result.stats && typeof result.stats === 'object' ? result.stats : result); });
                }
                case 'GetStats': return player.getStats(selection()).then(function (data) { return pairs(data); });
                case 'Flags': {
                    var features_1 = map(option);
                    return sdk.getFlags({
                        defaultFlags: map(value),
                        clientFeatures: Object.keys(features_1).map(function (name) { return ({ name: name, value: features_1[name] }); }),
                    }).then(function (flags) { return pairs(flags); });
                }
                case 'Warmup': return sdk.getPayments().then(function () { return undefined; });
                case 'PurchaseSigned':
                case 'PurchasesSigned': {
                    var version_2 = yandexGames.playerVersion;
                    return sdk.getPayments({ signed: true }).then(function (payments) {
                        if (!active() || version_2 !== yandexGames.playerVersion)
                            throw Error('Player changed or request expired.');
                        return op === 'PurchaseSigned'
                            ? payments.purchase({ id: value, developerPayload: option || undefined }) : payments.getPurchases();
                    }).then(function (receipt) {
                        if (typeof (receipt === null || receipt === void 0 ? void 0 : receipt.signature) !== 'string' || !receipt.signature)
                            throw Error('Missing signed purchase response.');
                        return { signature: receipt.signature };
                    });
                }
                case 'Purchase': return sdk.payments.purchase({ id: value, developerPayload: option || undefined }).then(function (product) {
                    if (!(product === null || product === void 0 ? void 0 : product.purchaseToken) || !product.productID)
                        throw Error('Invalid client purchase response.');
                    return product;
                });
                case 'Consume': return sdk.payments.consumePurchase(value);
                case 'Purchases': return sdk.payments.getPurchases().then(function (products) {
                    if (!Array.isArray(products) || products.some(function (p) { return !(p === null || p === void 0 ? void 0 : p.productID) || !p.purchaseToken; }))
                        throw Error('Invalid client purchases response.');
                    return { products: products };
                });
                case 'Catalog': return sdk.payments.getCatalog().then(function (products) { return ({
                    products: products.map(function (product) {
                        var image = product.getPriceCurrencyImage(value);
                        return {
                            id: product.id, title: product.title, description: product.description,
                            imageURI: product.imageURI, price: product.price, priceValue: product.priceValue,
                            priceCurrencyCode: product.priceCurrencyCode,
                            priceCurrencyImage: image.indexOf('//') === 0 ? 'https:' + image : image,
                        };
                    }),
                }); });
                case 'StickyStatus': return sdk.adv.getBannerAdvStatus();
                case 'StickyShow': return sdk.adv.showBannerAdv().then(function (result) {
                    return result.reason ? { stickyAdvIsShowing: false, reason: result.reason } : sdk.adv.getBannerAdvStatus();
                });
                case 'StickyHide': return sdk.adv.hideBannerAdv();
                case 'CanReview': return yandexGames.reviewRequested
                    ? Promise.resolve({ value: false, reason: 'REVIEW_ALREADY_REQUESTED' }) : sdk.feedback.canReview();
                case 'Review': return sdk.feedback.canReview().then(function (status) {
                    if (!status.value)
                        throw Error(status.reason || 'Review unavailable.');
                    if (!active())
                        return false;
                    if (yandexGames.reviewRequested)
                        throw Error('REVIEW_ALREADY_REQUESTED');
                    yandexGames.reviewRequested = true;
                    return sdk.feedback.requestReview().then(function (result) { return result.feedbackSent; });
                });
                case 'CanShortcut': return sdk.shortcut.canShowPrompt().then(function (result) { return result.canShow; });
                case 'Shortcut': return sdk.shortcut.showPrompt().then(function (result) { return result.outcome === 'accepted'; });
                case 'Fullscreen': {
                    var enabled_1 = value === 'on';
                    var screen_1 = sdk.screen.fullscreen;
                    if ((screen_1.status === 'on') === enabled_1)
                        return Promise.resolve(enabled_1);
                    return (enabled_1 ? screen_1.request() : screen_1.exit()).then(function () { return enabled_1; });
                }
                case 'Clipboard': return Promise.resolve(sdk.clipboard.writeText(value));
                case 'Games': return sdk.features.GamesAPI.getAllGames().then(function (result) { return ({
                    developerURL: result.developerURL, games: result.games.map(function (game) { return yandexGames.gameInfo(game); }),
                }); });
                case 'Game': return sdk.features.GamesAPI.getGameByID(Number(value)).then(function (result) {
                    return result.isAvailable && result.game ? { isAvailable: true, game: yandexGames.gameInfo(result.game) }
                        : { isAvailable: false };
                });
                default: throw Error('Unsupported SDK operation: ' + op);
            }
        },
        // Codes match AdEvent in C#. Each callback carries the original display id.
        showAd: function (id, callbackPtr, rewarded) {
            var emit = function (kind, message) {
                if (message === void 0) { message = ''; }
                var ptr = yandexGames.allocateUnmanagedString(message);
                try {
                    {{{ makeDynCall('viii', 'callbackPtr') }}}(id, kind, ptr);
                }
                finally {
                    _free(ptr);
                }
            };
            var onOpen = function () { return emit(0); };
            var onError = function (error) { return emit(4, String(error && error.message || error || 'Ad failed.')); };
            try {
                yandexGames.throwIfSdkNotInitialized();
                if (rewarded) {
                    yandexGames.sdk.adv.showRewardedVideo({ callbacks: {
                            onOpen: onOpen,
                            onError: onError,
                            onRewarded: function () { return emit(1); }, onClose: function () { return emit(2); },
                        } });
                }
                else {
                    yandexGames.sdk.adv.showFullscreenAdv({ callbacks: {
                            onOpen: onOpen,
                            onError: onError,
                            onOffline: function () { return emit(5); }, onClose: function (shown) { return emit(shown ? 3 : 2); },
                        } });
                }
            }
            catch (error) {
                onError(error);
            }
        },
        leaderboardDescription: function (leaderboard) {
            var _a, _b;
            var source = leaderboard.description || {};
            var format = source.score_format;
            var rawType = (format === null || format === void 0 ? void 0 : format.type) || source.type || '';
            var type = rawType === 'numberic' ? 'numeric' : rawType;
            var ascending = source.sort_order === 'ASC' ||
                (source.sort_order !== 'DESC' && source.invert_sort_order === true);
            return {
                appID: leaderboard.appID,
                default: leaderboard.default,
                description: {
                    type: type, // compatibility with the original C# field
                    score_format: { type: type, options: { decimal_offset: (_b = (_a = format === null || format === void 0 ? void 0 : format.options) === null || _a === void 0 ? void 0 : _a.decimal_offset) !== null && _b !== void 0 ? _b : 0 } },
                    sort_order: ascending ? 'ASC' : 'DESC',
                    invert_sort_order: ascending,
                },
                technicalName: leaderboard.name,
                title: Object.keys(leaderboard.title).map(function (locale) { return ({ locale: locale, name: leaderboard.title[locale] }); }),
            };
        },
        leaderboardFailure: function (error) {
            var _a;
            // Some SDK versions also report the very same failure to the Unity loader.
            // Always propagate it to the request callback, even without VerveTemplate.
            var failure = error;
            if ((failure === null || failure === void 0 ? void 0 : failure.stack) && /^404(?:\s|$)/.test(failure.message) && typeof Module !== 'undefined') {
                (_a = Module['onYandexLeaderboardNotFound']) === null || _a === void 0 ? void 0 : _a.call(Module, failure);
            }
            throw error;
        },
        leaderboardEntry: function (entry, size) {
            var player = entry.player;
            return {
                score: entry.score, extraData: entry.extraData, rank: entry.rank,
                formattedScore: entry.formattedScore,
                player: {
                    profilePicture: player.getAvatarSrc(size),
                    profilePictureSrcSet: player.getAvatarSrcSet(size),
                    lang: player.lang,
                    publicName: player.publicName,
                    scopePermissions: {
                        avatar: player.scopePermissions.avatar,
                        public_Name: player.scopePermissions.public_name,
                    },
                    uniqueID: player.uniqueID,
                },
            };
        },
        sessionCallback: 0,
        // The HTML5 manual uses timeline/payload. @types/ysdk 1.2 also describes transactions/data.
        sessionMoves: function (moves) {
            if (!Array.isArray(moves))
                throw Error('Invalid multiplayer timeline.');
            return moves.map(function (item) {
                var _a;
                if (!item || !Number.isFinite(item.time) || item.time < 0)
                    throw Error('Invalid transaction time.');
                var data = 'payload' in item ? item.payload : item.data;
                // Preserve the original JSON for Read<T>. Older clients also wrote numeric/boolean fields.
                var keys = data && typeof data === 'object' && !Array.isArray(data)
                    ? Object.keys(data).filter(function (key) { return ['string', 'number', 'boolean'].indexOf(typeof data[key]) >= 0; }) : [];
                return {
                    id: String((_a = item.id) !== null && _a !== void 0 ? _a : ''), time: Math.floor(item.time),
                    fields: { keys: keys, values: keys.map(function (key) { return String(data[key]); }) },
                    payloadJson: data === undefined ? '' : JSON.stringify(data), hasPayload: data !== undefined,
                };
            });
        },
        initSessions: function (value, fields, active) {
            var _a;
            var sdk = yandexGames.sdk;
            var options = JSON.parse(value);
            if (!Number.isInteger(options.count) || options.count < 0 || options.count > 10)
                throw Error('Expected 0 to 10 sessions.');
            // JsonUtility serializes null inline classes as default ranges. Keep only supplied keys.
            var meta = {};
            for (var _i = 0, _b = fields.split(''); _i < _b.length; _i++) {
                var n = _b[_i];
                var key = 'meta' + n;
                var range = options.meta[key];
                if (!range || !Number.isFinite(range.min) || !Number.isFinite(range.max) || range.min > range.max)
                    throw Error('Invalid session range.');
                meta[key] = range;
            }
            if (options.count && fields)
                options.meta = meta;
            else {
                delete options.count;
                delete options.meta;
            }
            if (!options.maxOpponentTurnTime)
                delete options.maxOpponentTurnTime;
            (_a = yandexGames.detachSessions) === null || _a === void 0 ? void 0 : _a.call(yandexGames);
            var bus = sdk;
            var send = function (kind, data) {
                var callback = yandexGames.sessionCallback;
                if (!callback || yandexGames.detachSessions !== detach)
                    return;
                var ptr = yandexGames.allocateUnmanagedString(JSON.stringify(data));
                try {
                    {{{ makeDynCall('vii', 'callback') }}}(kind, ptr);
                }
                finally {
                    _free(ptr);
                }
            };
            var transaction = function (event) {
                try {
                    send(0, { opponentId: String(event.opponentId), transactions: yandexGames.sessionMoves(event.transactions) });
                }
                catch (_a) {
                    send(2, { message: 'Invalid multiplayer transaction.' });
                }
            };
            // The HTML5 draft sends {opponentId}. Also accept the bare ID from the SDK example.
            var finish = function (event) {
                var opponentId = typeof event === 'string' ? event : event === null || event === void 0 ? void 0 : event.opponentId;
                if (typeof opponentId !== 'string' || !opponentId)
                    return send(2, { message: 'Invalid multiplayer finish.' });
                send(1, { opponentId: opponentId });
            };
            var detach = function () {
                if (yandexGames.detachSessions !== detach)
                    return;
                yandexGames.detachSessions = undefined;
                bus.off('multiplayer-sessions-transaction', transaction);
                bus.off('multiplayer-sessions-finish', finish);
            };
            return Promise.resolve().then(function () {
                if (options.isEventBased && options.count) {
                    yandexGames.detachSessions = detach;
                    bus.on('multiplayer-sessions-transaction', transaction);
                    bus.on('multiplayer-sessions-finish', finish);
                }
                return sdk.multiplayer.sessions.init(options);
            }).then(function (rows) {
                if (!active()) {
                    detach();
                    return;
                }
                if (!Array.isArray(rows) || rows.length > 10)
                    throw Error('Invalid multiplayer sessions.');
                return { opponents: rows.map(function (row) {
                        var _a, _b;
                        if (!row || row.id == null)
                            throw Error('Missing multiplayer session ID.');
                        var meta = row.meta || {};
                        return {
                            id: String(row.id), player: row.player,
                            meta: { meta1: meta.meta1, meta2: meta.meta2, meta3: meta.meta3, hasMeta1: meta.meta1 != null, hasMeta2: meta.meta2 != null, hasMeta3: meta.meta3 != null },
                            timeline: yandexGames.sessionMoves((_b = (_a = row.timeline) !== null && _a !== void 0 ? _a : row.transactions) !== null && _b !== void 0 ? _b : []),
                        };
                    }) };
            }).catch(function (error) { detach(); throw error; });
        },
        getYandexGamesSdkEnvironment: function () {
            var environmentJson = JSON.stringify(yandexGames.sdk.environment);
            return yandexGames.allocateUnmanagedString(environmentJson);
        },
        getServerTime: function () {
            var serverTime = yandexGames.sdk.serverTime().toString();
            return yandexGames.allocateUnmanagedString(serverTime);
        },
        screenIsFullscreen: function () {
            return yandexGames.sdk.screen.fullscreen.status === 'on';
        },
        getDeviceInfo: function () {
            var deviceInfo = {
                deviceType: yandexGames.sdk.deviceInfo.type,
                isMobile: yandexGames.sdk.deviceInfo.isMobile(),
                isTablet: yandexGames.sdk.deviceInfo.isTablet(),
                isDesktop: yandexGames.sdk.deviceInfo.isDesktop(),
                isTV: yandexGames.sdk.deviceInfo.isTV(),
            };
            var deviceInfoJson = JSON.stringify(deviceInfo);
            return yandexGames.allocateUnmanagedString(deviceInfoJson);
        },
        throwIfSdkNotInitialized: function () {
            if (!this.isInitialized)
                throw new Error('SDK is not initialized. Invoke YandexGamesSdk.Initialize() coroutine and wait for it to finish.');
        },
        allocateUnmanagedString: function (string) {
            var stringBufferSize = lengthBytesUTF8(string) + 1;
            var stringBufferPtr = _malloc(stringBufferSize);
            stringToUTF8(string, stringBufferPtr, stringBufferSize);
            return stringBufferPtr;
        },
    },
    YandexGamesSdkInitialize: function (id, callbackPtr) {
        yandexGames.yandexGamesSdkInitialize(id, callbackPtr);
    },
    YandexGamesSdkGameReady: function () {
        yandexGames.throwIfSdkNotInitialized();
        yandexGames.gameReady();
    },
    YandexGamesSdkGameStart: function () {
        yandexGames.throwIfSdkNotInitialized();
        yandexGames.gameStart();
    },
    YandexGamesSdkGameStop: function () {
        yandexGames.throwIfSdkNotInitialized();
        yandexGames.gameStop();
    },
    AddGamePauseListener: function (gamePausedCallbackPtr) {
        yandexGames.pauseCallbackPtr = gamePausedCallbackPtr;
        if (yandexGames.paused)
            {{{ makeDynCall('vi', 'gamePausedCallbackPtr') }}}(true);
    },
    RegisterPlatformEvents: function (callback) {
        yandexGames.watchPlatform(callback);
    },
    GetPlayerAccountIsAuthorized: function () {
        return yandexGames.isInitialized && !yandexGames.selecting && yandexGames.playerAccount.isAuthorized();
    },
    DispatchExitEvent: function () {
        var _a, _b, _c;
        var sdk = yandexGames.sdk;
        if (((_b = (_a = sdk === null || sdk === void 0 ? void 0 : sdk.deviceInfo) === null || _a === void 0 ? void 0 : _a.isTV) === null || _b === void 0 ? void 0 : _b.call(_a)) && ((_c = sdk.EVENTS) === null || _c === void 0 ? void 0 : _c.EXIT))
            Promise.resolve().then(function () { return sdk.dispatchEvent(sdk.EVENTS.EXIT); }).catch(function () { return console.error('Exit failed.'); });
    },
    SdkCall: function (id, reply, operationPtr, valuePtr, optionPtr) {
        var operation = UTF8ToString(operationPtr);
        var value = UTF8ToString(valuePtr);
        var option = UTF8ToString(optionPtr);
        var interactive = ['Authorize', 'Purchase', 'PurchaseSigned', 'Review', 'Shortcut'].indexOf(operation) !== -1;
        var scoped = ['Save', 'Load', 'Keys', 'SetStats', 'Increment', 'GetStats', 'Purchase', 'Purchases',
            'PurchaseSigned', 'PurchasesSigned', 'Consume', 'SessionInit', 'SessionCommit', 'SessionPush'].indexOf(operation) >= 0;
        var request = scoped ? yandexGames.playerRequest : yandexGames.request;
        request(id, reply, function (active) {
            yandexGames.throwIfSdkNotInitialized();
            return Promise.resolve(yandexGames.execute(operation, value, option, active));
        }, interactive ? 300000 : 15000, operation === 'SessionInit' ? function () { var _a; return (_a = yandexGames.detachSessions) === null || _a === void 0 ? void 0 : _a.call(yandexGames); } : undefined);
    },
    ShowSdkAd: function (id, callbackPtr, rewarded) {
        yandexGames.showAd(id, callbackPtr, !!rewarded);
    },
    PlayerAccountGetProfileData: function (id, callbackPtr, pictureSizePtr) {
        var size = UTF8ToString(pictureSizePtr);
        yandexGames.playerRequest(id, callbackPtr, function () {
            yandexGames.throwIfSdkNotInitialized();
            return yandexGames.playerAccountGetProfileData(size);
        });
    },
    LeaderboardGetDescription: function (id, callbackPtr, namePtr) {
        var name = UTF8ToString(namePtr);
        yandexGames.request(id, callbackPtr, function () {
            yandexGames.throwIfSdkNotInitialized();
            return yandexGames.sdk.leaderboards.getDescription(name)
                .then(yandexGames.leaderboardDescription, yandexGames.leaderboardFailure);
        });
    },
    LeaderboardSetScore: function (id, callbackPtr, namePtr, score, extraDataPtr) {
        var name = UTF8ToString(namePtr);
        var extraData = UTF8ToString(extraDataPtr) || undefined;
        yandexGames.playerRequest(id, callbackPtr, function (active) {
            yandexGames.throwIfSdkNotInitialized();
            if (!yandexGames.playerAccount.isAuthorized())
                throw new Error('Needs authorization.');
            return yandexGames.sdk.isAvailableMethod('leaderboards.setScore').then(function (available) {
                if (!active())
                    return;
                if (!available)
                    throw new Error('leaderboards.setScore unavailable.');
                return yandexGames.sdk.leaderboards.setScore(name, score, extraData)
                    .catch(yandexGames.leaderboardFailure);
            });
        });
    },
    LeaderboardGetPlayerEntry: function (id, callbackPtr, namePtr, pictureSizePtr) {
        var name = UTF8ToString(namePtr);
        var size = UTF8ToString(pictureSizePtr);
        yandexGames.playerRequest(id, callbackPtr, function (active) {
            yandexGames.throwIfSdkNotInitialized();
            if (!yandexGames.playerAccount.isAuthorized())
                throw new Error('Needs authorization.');
            return yandexGames.sdk.isAvailableMethod('leaderboards.getPlayerEntry').then(function (available) {
                if (!active() || !available)
                    throw new Error('leaderboards.getPlayerEntry unavailable.');
                return yandexGames.sdk.leaderboards.getPlayerEntry(name).catch(yandexGames.leaderboardFailure);
            }).then(function (entry) { return yandexGames.leaderboardEntry(entry, size); }).catch(function (error) {
                if (error && error.code === 'LEADERBOARD_PLAYER_NOT_PRESENT')
                    return null;
                throw error;
            });
        });
    },
    LeaderboardGetEntries: function (id, callbackPtr, namePtr, top, around, includeSelf, pictureSizePtr) {
        var name = UTF8ToString(namePtr);
        var size = UTF8ToString(pictureSizePtr);
        yandexGames.playerRequest(id, callbackPtr, function () {
            yandexGames.throwIfSdkNotInitialized();
            return yandexGames.sdk.leaderboards.getEntries(name, {
                includeUser: !!includeSelf && yandexGames.playerAccount.isAuthorized(),
                quantityAround: around,
                quantityTop: top,
            }).then(function (response) { return ({
                leaderboard: yandexGames.leaderboardDescription(response.leaderboard),
                ranges: response.ranges,
                userRank: response.userRank,
                entries: response.entries.map(function (entry) { return yandexGames.leaderboardEntry(entry, size); }),
            }); }, yandexGames.leaderboardFailure);
        });
    },
    RegisterSessionEvents: function (callback) {
        yandexGames.sessionCallback = callback;
    },
    GetYandexGamesSdkEnvironment: function () {
        yandexGames.throwIfSdkNotInitialized();
        return yandexGames.getYandexGamesSdkEnvironment();
    },
    ServerTimeGetTime: function () {
        yandexGames.throwIfSdkNotInitialized();
        return yandexGames.getServerTime();
    },
    ScreenIsFullScreen: function () {
        yandexGames.throwIfSdkNotInitialized();
        return yandexGames.screenIsFullscreen();
    },
    GetDeviceInfo: function () {
        yandexGames.throwIfSdkNotInitialized();
        return yandexGames.getDeviceInfo();
    },
    GamesAPIOpenLink: function (urlPtr) {
        var url = UTF8ToString(urlPtr);
        window.open(url);
    }
};
autoAddDeps(yandexGamesLibrary, '$yandexGames');
mergeInto(LibraryManager.library, yandexGamesLibrary);
