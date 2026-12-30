// Unity inserts .jspre inside its player factory. Shadow the API locally so
// Unity's JSPI fallback cannot change the host page or another player.
var WebAssembly = globalThis.WebAssembly;
if (Module["verveTouchCompatibility"] === true) {
    WebAssembly = Object.create(WebAssembly, {
        promising: { value: undefined, writable: true },
        Suspending: { value: undefined, writable: true }
    });
}
