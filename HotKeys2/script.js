const doc = document;
const OnKeyDownMethodName = "OnKeyDown";
const NonTextInputTypes = ["button", "checkbox", "color", "file", "image", "radio", "range", "reset", "submit",];
const InputTageName = "INPUT";
const keydown = "keydown";
class HotkeyEntry {
    constructor(dotNetObj, mode, modifiers, keyEntry, exclude, excludeSelector, state) {
        this.dotNetObj = dotNetObj;
        this.mode = mode;
        this.modifiers = modifiers;
        this.keyEntry = keyEntry;
        this.exclude = exclude;
        this.excludeSelector = excludeSelector;
        this.state = state;
    }
    action() {
        this.dotNetObj.invokeMethodAsync('InvokeAction');
    }
}
const addKeyDownEventListener = (target, listener) => target.addEventListener(keydown, listener);
const removeKeyDownEventListener = (target, listener) => target.removeEventListener(keydown, listener);
const convertToKeyName = (ev) => {
    const convertToKeyNameMap = {
        "OS": "Meta",
        "Decimal": "Period",
    };
    return convertToKeyNameMap[ev.key] || ev.key;
};
const startsWith = (str, prefix) => str.startsWith(prefix);
const isExcludeTarget = (entry, targetElement, tagName, type, ignoreExcludeFlags) => {
    const exclude = ignoreExcludeFlags ? 0 : entry.exclude;
    if ((exclude & 1) !== 0) {
        if (tagName === InputTageName && NonTextInputTypes.every(t => t !== (type === null || type === void 0 ? void 0 : type.toLowerCase())))
            return true;
    }
    if ((exclude & 2) !== 0) {
        if (tagName === InputTageName && NonTextInputTypes.some(t => t === (type === null || type === void 0 ? void 0 : type.toLowerCase())))
            return true;
    }
    if ((exclude & 4) !== 0) {
        if (tagName === "TEXTAREA")
            return true;
    }
    if ((exclude & 8) !== 0) {
        if (targetElement.isContentEditable)
            return true;
    }
    if (entry.excludeSelector !== '' && targetElement.matches(entry.excludeSelector))
        return true;
    return false;
};
const createKeydownHandler = (callback) => {
    return (ev) => {
        if (typeof (ev["altKey"]) === 'undefined')
            return;
        if (ev.isComposing || ev.keyCode === 229)
            return;
        const numLock = ev.getModifierState('NumLock');
        const shiftKey = (numLock && ev.code.match(/^Numpad([0-9]|Decimal)$/) && !ev.key.match(/^[0-9\.]$/)) ? true : ev.shiftKey;
        const modifiers = (shiftKey ? 1 : 0) +
            (ev.ctrlKey ? 2 : 0) +
            (ev.altKey ? 4 : 0) +
            (ev.metaKey ? 8 : 0);
        const key = convertToKeyName(ev);
        const code = ev.code;
        const targets = [ev.target, ev.composedPath()[0]]
            .filter(e => e)
            .map(e => [e, e.tagName, e.getAttribute('type')]);
        const result = callback(modifiers, key, code, targets);
        if (result.preventDefault)
            ev.preventDefault();
        if (result.stopPropagation)
            ev.stopPropagation();
    };
};
export const createContext = (scopeElement) => {
    let idSeq = 0;
    const hotKeyEntries = new Map();
    const eventTarget = scopeElement || doc;
    const onKeyDown = (modifiers, key, code, targets) => {
        let preventDefault = false;
        let stopPropagation = false;
        const ignoreExcludeFlags = targets[0][0] === scopeElement;
        hotKeyEntries.forEach(entry => {
            if (!entry.state.disabled) {
                const byCode = entry.mode === 1;
                const eventKeyEntry = byCode ? code : key;
                const keyEntry = entry.keyEntry;
                if (keyEntry !== eventKeyEntry)
                    return;
                const eventModkeys = byCode ? modifiers : (modifiers & (0xffff ^ 1));
                let entryModKeys = byCode ? entry.modifiers : (entry.modifiers & (0xffff ^ 1));
                if (startsWith(keyEntry, "Shift") && byCode)
                    entryModKeys |= 1;
                if (startsWith(keyEntry, "Control"))
                    entryModKeys |= 2;
                if (startsWith(keyEntry, "Alt"))
                    entryModKeys |= 4;
                if (startsWith(keyEntry, "Meta"))
                    entryModKeys |= 8;
                if (eventModkeys !== entryModKeys)
                    return;
                if (targets.some(([targetElement, tagName, type]) => isExcludeTarget(entry, targetElement, tagName, type, ignoreExcludeFlags)))
                    return;
                preventDefault = preventDefault || entry.state.preventDefault;
                stopPropagation = stopPropagation || entry.state.stopPropagation;
                entry.action();
            }
        });
        return { preventDefault, stopPropagation };
    };
    const keydownHandler = createKeydownHandler(onKeyDown);
    addKeyDownEventListener(eventTarget, keydownHandler);
    return {
        register: (dotNetObj, mode, modifiers, keyEntry, exclude, excludeSelector, initialState) => {
            const id = idSeq++;
            const hotKeyEntry = new HotkeyEntry(dotNetObj, mode, modifiers, keyEntry, exclude, excludeSelector, initialState);
            hotKeyEntries.set(id, hotKeyEntry);
            return id;
        },
        update: (id, state) => {
            const hotkeyEntry = hotKeyEntries.get(id);
            if (!hotkeyEntry)
                return;
            hotkeyEntry.state = state;
        },
        unregister: (id) => {
            if (id === -1)
                return;
            hotKeyEntries.delete(id);
        },
        dispose: () => {
            removeKeyDownEventListener(eventTarget, keydownHandler);
            hotKeyEntries.clear();
        }
    };
};
export const handleKeyEvent = (hotKeysWrapper, isWasm) => {
    const onKeyDown = (modifiers, key, code, targets) => {
        const [, tagName, type] = targets[0];
        if (isWasm) {
            const preventDefault = hotKeysWrapper.invokeMethod(OnKeyDownMethodName, modifiers, tagName, type, key, code);
            return { preventDefault, stopPropagation: false };
        }
        else {
            hotKeysWrapper.invokeMethodAsync(OnKeyDownMethodName, modifiers, tagName, type, key, code);
            return { preventDefault: false, stopPropagation: false };
        }
    };
    const keydownHandler = createKeydownHandler(onKeyDown);
    addKeyDownEventListener(doc, keydownHandler);
    return {
        dispose: () => { removeKeyDownEventListener(doc, keydownHandler); }
    };
};
