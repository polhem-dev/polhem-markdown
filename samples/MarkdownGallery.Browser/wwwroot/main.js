import { dotnet } from './_framework/dotnet.js';

// While an input method composes, the browser still sends keydown for each key, with isComposing set or key code 229.
// Avalonia.Browser 12.x writes the key of an unhandled keydown as text, so the Latin letters typed into the input
// method land in the text box. Those keydowns are kept from Avalonia here; the composed text still arrives through
// compositionend.
globalThis.addEventListener('keydown', event => {
    if (event.isComposing || event.keyCode === 229) {
        event.stopImmediatePropagation();
    }
}, { capture: true });

// Diagnostics for the input method trial: every keyboard, composition and input event, in order.
if (new URLSearchParams(globalThis.location.search).has('ime-log')) {
    for (const type of ['keydown', 'keyup', 'compositionstart', 'compositionupdate', 'compositionend', 'beforeinput', 'input']) {
        globalThis.addEventListener(type, event => {
            console.log(`[ime] ${type} key=${event.key ?? ''} code=${event.code ?? ''} keyCode=${event.keyCode ?? ''} `
                + `isComposing=${event.isComposing ?? ''} inputType=${event.inputType ?? ''} data=${JSON.stringify(event.data ?? null)} `
                + `value=${JSON.stringify(event.target?.value ?? null)}`);
        }, { capture: true });
    }
}

const runtime = await dotnet.withApplicationArgumentsFromQuery().create();
const config = runtime.getConfig();
await runtime.runMain(config.mainAssemblyName, [globalThis.location.href]);
