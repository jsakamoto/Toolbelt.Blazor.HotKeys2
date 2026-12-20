
// Constants

const enum Exclude {
    None = 0,
    InputText = 0b0001,
    InputNonText = 0b0010,
    TextArea = 0b0100,
    ContentEditable = 0b1000
}

const enum ModCodes {
    None = 0,
    Shift = 0x01,
    Control = 0x02,
    Alt = 0x04,
    Meta = 0x08
}

const enum HotKeyMode {
    ByKey,
    ByCode
}

const doc = document;

const OnKeyDownMethodName = "OnKeyDown";

const NonTextInputTypes = ["button", "checkbox", "color", "file", "image", "radio", "range", "reset", "submit",];

const InputTageName = "INPUT";

const keydown = "keydown";

class HotkeyEntry {

    constructor(
        private dotNetObj: any,
        public mode: HotKeyMode,
        public modifiers: ModCodes,
        public keyEntry: string,
        public exclude: Exclude,
        public excludeSelector: string,
        public state: HotKeyEntryState
    ) { }

    public action(): void {
        this.dotNetObj.invokeMethodAsync('InvokeAction');
    }
}

// Static Functions

const addKeyDownEventListener = (target: EventTarget, listener: (ev: KeyboardEvent) => void) => target.addEventListener(keydown, listener as EventListener);

const removeKeyDownEventListener = (target: EventTarget, listener: (ev: KeyboardEvent) => void) => target.removeEventListener(keydown, listener as EventListener);

const convertToKeyName = (ev: KeyboardEvent): string => {
    const convertToKeyNameMap: { [key: string]: string } = {
        "OS": "Meta",
        "Decimal": "Period",
    };
    return convertToKeyNameMap[ev.key] || ev.key;
}

const startsWith = (str: string, prefix: string): boolean => str.startsWith(prefix);

const isExcludeTarget = (entry: HotkeyEntry, targetElement: HTMLElement, tagName: string, type: string | null, ignoreExcludeFlags: boolean): boolean => {

    const exclude = ignoreExcludeFlags ? Exclude.None : entry.exclude;
    if ((exclude & Exclude.InputText) !== 0) {
        if (tagName === InputTageName && NonTextInputTypes.every(t => t !== type?.toLowerCase())) return true;
    }
    if ((exclude & Exclude.InputNonText) !== 0) {
        if (tagName === InputTageName && NonTextInputTypes.some(t => t === type?.toLowerCase())) return true;
    }
    if ((exclude & Exclude.TextArea) !== 0) {
        if (tagName === "TEXTAREA") return true;
    }
    if ((exclude & Exclude.ContentEditable) !== 0) {
        if (targetElement.isContentEditable) return true;
    }

    if (entry.excludeSelector !== '' && targetElement.matches(entry.excludeSelector)) return true;

    return false;
}

type KeyEventTarget = [HTMLElement, string, string | null];
type KeyEventResult = { preventDefault: boolean, stopPropagation: boolean };
type KeyEventHandler = (modifiers: ModCodes, key: string, code: string, targets: KeyEventTarget[]) => KeyEventResult;
type HotKeyEntryState = { disabled: boolean, preventDefault: boolean, stopPropagation: boolean };

const createKeydownHandler = (callback: KeyEventHandler) => {
    return (ev: KeyboardEvent) => {
        if (typeof (ev["altKey"]) === 'undefined') return;

        // Keys typed during IME composition belong to the IME. Safari reports the confirming Enter with isComposing=false but keyCode 229.
        if (ev.isComposing || ev.keyCode === 229) return;

        // Check if NumLock is active and adjust shiftKey accordingly for Numpad keys (Issue #32 (https://github.com/jsakamoto/Toolbelt.Blazor.HotKeys2/issues/32))
        const numLock = ev.getModifierState('NumLock');
        const shiftKey = (numLock && ev.code.match(/^Numpad([0-9]|Decimal)$/) && !ev.key.match(/^[0-9\.]$/)) ? true : ev.shiftKey;

        const modifiers =
            (shiftKey ? ModCodes.Shift : 0) +
            (ev.ctrlKey ? ModCodes.Control : 0) +
            (ev.altKey ? ModCodes.Alt : 0) +
            (ev.metaKey ? ModCodes.Meta : 0);
        const key = convertToKeyName(ev);
        const code = ev.code;

        const targets = [ev.target as HTMLElement, ev.composedPath()[0] as HTMLElement | undefined]
            .filter(e => e)
            .map<KeyEventTarget>(e => [e!, e!.tagName, e!.getAttribute('type')]);

        const result = callback(modifiers, key, code, targets);
        if (result.preventDefault) ev.preventDefault();
        if (result.stopPropagation) ev.stopPropagation();
    }
}

export const createContext = (scopeElement?: HTMLElement | null) => {
    let idSeq: number = 0;
    const hotKeyEntries = new Map<number, HotkeyEntry>();
    const eventTarget: EventTarget = scopeElement || doc;

    const onKeyDown: KeyEventHandler = (modifiers, key, code, targets) => {
        let preventDefault = false;
        let stopPropagation = false;

        // The Exclude flags don't apply to the scope element itself, because it is often a textarea or an input.
        // (For a shadow host, "event.target" is the host itself, so its inner elements are also treated as the scope element.)
        const ignoreExcludeFlags = targets[0][0] === scopeElement;

        hotKeyEntries.forEach(entry => {

            if (!entry.state.disabled) {
                const byCode = entry.mode === HotKeyMode.ByCode;
                const eventKeyEntry = byCode ? code : key;
                const keyEntry = entry.keyEntry;

                if (keyEntry !== eventKeyEntry) return;

                const eventModkeys = byCode ? modifiers : (modifiers & (0xffff ^ ModCodes.Shift));
                let entryModKeys = byCode ? entry.modifiers : (entry.modifiers & (0xffff ^ ModCodes.Shift));
                if (startsWith(keyEntry, "Shift") && byCode) entryModKeys |= ModCodes.Shift;
                if (startsWith(keyEntry, "Control")) entryModKeys |= ModCodes.Control;
                if (startsWith(keyEntry, "Alt")) entryModKeys |= ModCodes.Alt;
                if (startsWith(keyEntry, "Meta")) entryModKeys |= ModCodes.Meta;
                if (eventModkeys !== entryModKeys) return;

                if (targets.some(([targetElement, tagName, type]) => isExcludeTarget(entry, targetElement, tagName, type, ignoreExcludeFlags))) return;

                preventDefault = preventDefault || entry.state.preventDefault;
                stopPropagation = stopPropagation || entry.state.stopPropagation;
                entry.action();
            }
        });

        return { preventDefault, stopPropagation };
    }

    const keydownHandler = createKeydownHandler(onKeyDown);

    addKeyDownEventListener(eventTarget, keydownHandler);

    return {
        register: (dotNetObj: any, mode: HotKeyMode, modifiers: ModCodes, keyEntry: string, exclude: Exclude, excludeSelector: string, initialState: HotKeyEntryState): number => {
            const id = idSeq++;
            const hotKeyEntry = new HotkeyEntry(dotNetObj, mode, modifiers, keyEntry, exclude, excludeSelector, initialState);
            hotKeyEntries.set(id, hotKeyEntry);
            return id;
        },

        update: (id: number, state: HotKeyEntryState): void => {
            const hotkeyEntry = hotKeyEntries.get(id);
            if (!hotkeyEntry) return;
            hotkeyEntry.state = state;
        },

        unregister: (id: number): void => {
            if (id === -1) return;
            hotKeyEntries.delete(id);
        },

        dispose: (): void => {
            removeKeyDownEventListener(eventTarget, keydownHandler);
            hotKeyEntries.clear();
        }
    };
}

export const handleKeyEvent = (hotKeysWrapper: any, isWasm: boolean) => {

    const onKeyDown: KeyEventHandler = (modifiers, key, code, targets: KeyEventTarget[]) => {
        const [, tagName, type] = targets[0];
        if (isWasm) {
            const preventDefault: boolean = hotKeysWrapper.invokeMethod(OnKeyDownMethodName, modifiers, tagName, type, key, code);
            return { preventDefault, stopPropagation: false };
        } else {
            hotKeysWrapper.invokeMethodAsync(OnKeyDownMethodName, modifiers, tagName, type, key, code);
            return { preventDefault: false, stopPropagation: false };
        }
    }

    const keydownHandler = createKeydownHandler(onKeyDown);

    addKeyDownEventListener(doc, keydownHandler);

    return {
        dispose: () => { removeKeyDownEventListener(doc, keydownHandler); }
    };
}
