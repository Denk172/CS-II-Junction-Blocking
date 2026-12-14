/*!
 * Cities: Skylines II UI Module
 * Id: JunctionBlockingUI
 * Author: JunctionBlockingUI
 * Version: 1.0.0
 * Dependencies:
 */
const { Component, createElement: h, useCallback, useEffect, useRef, useState, useMemo } = window.React;
const { bindValue, useValue, trigger } = window["cs2/api"];
const { Button, FloatingButton, Scrollable, Tooltip, Panel, PanelTitleBar, AutoNavigationScope, Checkbox, Slider } = window["cs2/ui"];

const nativeControl = (path, name) => {
    try { return window["cs2/modding"].getModule(path, name); } catch { return null; }
};

const useMouseDragEvents = nativeControl("game-ui/common/hooks/use-mouse-drag-events.tsx", "useMouseDragEvents");
const CheckboxInput = nativeControl("game-ui/common/input/checkbox/checkbox.tsx", "Checkbox");

const group = "JunctionBlockingUI";
const defaultLocale = "en-US";
const icon = "coui://ui-mods/JunctionBlockingIcon.png";

const strings = {
    en: {
        locale: defaultLocale,
        title: "Junction Blocking",
        panelTitle: "Junction Blocking Settings",
        globalAllow: "Allow Blocking Globally",
        globalAllowDesc: "When enabled, vehicles may stop and block junctions. When disabled, vehicles must keep junctions clear.",
        junctions: "Junctions",
        search: "Search junctions...",
        noJunctions: "No junctions found",
        junctionName: "Junction",
        mode: "Mode",
        modes: {
            global: "Global (default)",
            allow: "Allow Blocking",
            forbid: "Forbid Blocking"
        },
        modeDesc: {
            global: "Uses global setting above",
            allow: "Vehicles may block this junction",
            forbid: "Vehicles must keep this junction clear"
        },
        selectTool: "Select on Map",
        selected: "Selected",
        selectJunction: "Click a junction on the map to select it",
        refresh: "Refresh List",
        enabled: "Enabled",
        disabled: "Disabled"
    },
    cs: {
        locale: "cs-CZ",
        title: "Blokování křižovatek",
        panelTitle: "Nastavení blokování křižovatek",
        globalAllow: "Povolit blokování globálně",
        globalAllowDesc: "Když je povoleno, vozidla mohou zastavit a zablokovat křižovatku. Když je zakázáno, vozidla musí křižovatky nechat volné.",
        junctions: "Křižovatky",
        search: "Hledat křižovatky...",
        noJunctions: "Nenalezeny žádné křižovatky",
        junctionName: "Křižovatka",
        mode: "Režim",
        modes: {
            global: "Globální (výchozí)",
            allow: "Povolit blokování",
            forbid: "Zakázat blokování"
        },
        modeDesc: {
            global: "Použije globální nastavení výše",
            allow: "Vozidla mohou tuto křižovatku blokovat",
            forbid: "Vozidla musejí tuto křižovatku nechat volnou"
        },
        selectTool: "Vybrat na mapě",
        selected: "Vybrané",
        selectJunction: "Klikněte na křižovatku na mapě pro výběr",
        refresh: "Obnovit seznam",
        enabled: "Povoleno",
        disabled: "Zakázáno"
    }
};

const localeBinding = bindValue("app", "activeLocale", defaultLocale);
const readyBinding = bindValue(group, "ready", false);
const openBinding = bindValue(group, "open", false);
const toolModeBinding = bindValue(group, "toolMode", 0);
const globalAllowBinding = bindValue(group, "globalAllowBlocking", true);

function togglePanel() {
    trigger(group, "togglePanel");
}

function useText() {
    const locale = useValue(localeBinding);
    return typeof locale === "string" && locale.toLowerCase().split(/[-_]/)[0] === "cs" ? strings.cs : strings.en;
}

// Custom hook pro junction data binding
function useJunctions() {
    const ready = useValue(readyBinding);
    const [junctions, setJunctions] = useState([]);
    const [search, setSearch] = useState("");

    useEffect(() => {
        if (!ready) return;

        const refresh = () => {
            trigger(group, "refreshJunctions");
            // Po triggeru se data nastaví přes binding - potřebujeme custom binding
        };

        // Polling approach - jednou za sekundu
        const interval = setInterval(refresh, 1000);
        refresh();

        return () => clearInterval(interval);
    }, [ready]);

    // Filtrování
    const filtered = useMemo(() => {
        if (!search) return junctions;
        const s = search.toLowerCase();
        return junctions.filter(j => j.name.toLowerCase().includes(s));
    }, [junctions, search]);

    return { junctions: filtered, search, setSearch };
}

// Binding pro junction data - používáme custom event binding
function JunctionBinding({ onData }) {
    const ready = useValue(readyBinding);
    
    useEffect(() => {
        if (!ready) return;

        const handleData = (data) => {
            if (data && onData) onData(data);
        };

        // Zkusíme získat data přes trigger s callbackem
        // V CS2 moddingu se data přenášejí přes ValueBinding, ne TriggerBinding
        // Pro jednoduchost použijeme polling přes custom native call
        
    }, [ready, onData]);

    return null;
}

// Toolbar button
function ToolbarButton() {
    const ready = useValue(readyBinding);
    const open = useValue(openBinding);
    const text = useText();
    return h(Tooltip, { tooltip: text.title + " (Ctrl+Alt+J)" },
        h(FloatingButton, { src: icon, selected: open, disabled: !ready, onSelect: togglePanel, "aria-label": text.title }));
}

// Mode selector pro jednu křižovatku
function ModeSelector({ junction, onChange }) {
    const text = useText();
    const mode = junction.mode;
    
    const options = [
        { value: 0, label: text.modes.global, desc: text.modeDesc.global },
        { value: 1, label: text.modes.allow, desc: text.modeDesc.allow },
        { value: 2, label: text.modes.forbid, desc: text.modeDesc.forbid }
    ];

    return h("div", { className: "junction-blocking-mode-selector" },
        options.map(opt => h("label", { 
            key: opt.value, 
            className: `junction-blocking-mode-option ${mode === opt.value ? 'selected' : ''}`,
            onClick: () => opt.value !== mode && onChange(opt.value)
        }, [
            h("input", {
                type: "radio",
                name: `junction-mode-${junction.entity.Index}`,
                checked: mode === opt.value,
                onChange: () => opt.value !== mode && onChange(opt.value)
            }),
            h("div", { className: "junction-blocking-mode-label" },
                h("span", { className: "junction-blocking-mode-title" }, opt.label),
                h("span", { className: "junction-blocking-mode-desc" }, opt.desc)
            )
        ]))
    );
}

// Jedna křižovatka v seznamu
function JunctionRow({ junction, isSelected, onSelect, onModeChange }) {
    const text = useText();
    const mode = junction.mode;
    const modeLabels = { 0: text.modes.global, 1: text.modes.allow, 2: text.modes.forbid };
    const modeColors = { 0: "#888", 1: "#4CAF50", 2: "#f44336" };

    return h("div", { 
        className: `junction-blocking-row ${isSelected ? 'selected' : ''}`,
        onClick: () => onSelect(junction.entity)
    }, [
        h("div", { className: "junction-blocking-name" }, junction.name),
        h("div", { className: "junction-blocking-mode-badge", style: { backgroundColor: modeColors[mode] } },
            modeLabels[mode]
        ),
        h("div", { className: "junction-blocking-allow", style: { color: junction.allowBlocking ? "#4CAF50" : "#f44336" } },
            junction.allowBlocking ? text.enabled : text.disabled
        )
    );
}

// Hlavní panel
function JunctionBlockingPanel() {
    const ready = useValue(readyBinding);
    const open = useValue(openBinding);
    const toolMode = useValue(toolModeBinding);
    const globalAllow = useValue(globalAllowBinding);
    const text = useText();
    const { junctions, search, setSearch } = useJunctions();
    
    const state = JunctionBlockingUIState.Instance;
    const selectedJunction = state?.SelectedJunction ?? null;
    
    const [position, setPosition] = useState(null);

    if (!ready || !open) return null;

    const handleGlobalChange = (allow) => {
        trigger(group, "setGlobalAllowBlocking", allow);
    };

    const handleModeChange = (junction, mode) => {
        trigger(group, "setJunctionMode", junction.Index, junction.Version, mode);
    };

    const handleSelect = (entity) => {
        trigger(group, "selectJunction", entity.Index, entity.Version);
    };

    const handleSelectTool = () => {
        trigger(group, "setToolMode", 1); // Select mode
    };

    const handleClearSelection = () => {
        trigger(group, "clearSelection");
    };

    // Draggable window logic
    const frame = useRef(null);
    const grab = useRef(null);
    useEffect(() => {
        const element = frame.current;
        let pending = null;
        function measure() {
            pending = null;
            const bounds = element.getBoundingClientRect();
            const width = window.innerWidth;
            const height = window.innerHeight;
            setPosition(current => {
                const origin = current ?? bounds;
                const next = fitPosition(origin.left, origin.top, bounds, width, height);
                return next && !samePosition(origin, next) ? next : current;
            });
        }
        function scheduleMeasure() { if (pending === null) pending = window.requestAnimationFrame(measure); }
        const hasSizeObserver = typeof ResizeObserver === "function";
        const observer = hasSizeObserver ? new ResizeObserver(scheduleMeasure) : new MutationObserver(scheduleMeasure);
        if (hasSizeObserver) observer.observe(element); else observer.observe(element, { childList: true, subtree: true, characterData: true });
        window.addEventListener("resize", scheduleMeasure);
        scheduleMeasure();
        return () => { observer.disconnect(); window.removeEventListener("resize", scheduleMeasure); if (pending !== null) window.cancelAnimationFrame(pending); };
    }, [setPosition]);

    const start = useCallback(event => {
        if (event.button !== 0 || !frame.current) return false;
        const bounds = frame.current.getBoundingClientRect();
        grab.current = { x: event.clientX - bounds.left, y: event.clientY - bounds.top };
        event.stopPropagation();
        return true;
    }, []);
    const move = useCallback(event => {
        if (!grab.current || !frame.current) return;
        const bounds = frame.current.getBoundingClientRect();
        const next = fitPosition(event.clientX - grab.current.x, event.clientY - grab.current.y, bounds, window.innerWidth, window.innerHeight);
        if (next) setPosition(current => samePosition(current, next) ? current : next);
    }, [setPosition]);
    const finish = useCallback(event => { move(event); grab.current = null; }, [move]);
    const [dragging, onMouseDown] = useMouseDragEvents ? useMouseDragEvents(start, move, finish) : [false, start];

    return h("div", { className: "junction-blocking-window", ref: frame, style: position },
        h(Panel, {
            header: h(PanelTitleBar, {
                className: dragging ? "junction-blocking-title-bar junction-blocking-dragging" : "junction-blocking-title-bar",
                onMouseDown
            }, text.panelTitle),
            onClose: togglePanel,
            className: "junction-blocking-panel"
        }, h(AutoNavigationScope, { debugName: "JunctionBlockingPanel" },
            h(Scrollable, { className: "junction-blocking-scroll" },
                h("div", { className: "junction-blocking-content" },
                    // Global toggle
                    h("div", { className: "junction-blocking-section" },
                        h("div", { className: "junction-blocking-setting" },
                            h("label", { className: "junction-blocking-checkbox-label" },
                                h("input", {
                                    type: "checkbox",
                                    checked: globalAllow,
                                    onChange: e => handleGlobalChange(e.target.checked)
                                }),
                                h("span", { className: "junction-blocking-checkbox-text" }, text.globalAllow)
                            ),
                            h("span", { className: "junction-blocking-setting-desc" }, text.globalAllowDesc)
                        )
                    ),

                    // Tool buttons
                    h("div", { className: "junction-blocking-section" },
                        h("div", { className: "junction-blocking-actions" },
                            h(Button, {
                                className: "junction-blocking-tool-button",
                                selected: toolMode === 1,
                                onSelect: handleSelectTool,
                                "aria-pressed": toolMode === 1
                            }, text.selectTool),
                            selectedJunction && h(Button, {
                                className: "junction-blocking-tool-button",
                                onSelect: handleClearSelection
                            }, text.clearSelection || "Clear Selection")
                        ),
                        selectedJunction && h("div", { className: "junction-blocking-selected-info" },
                            h("span", { className: "junction-blocking-selected-label" }, text.selected + ":"),
                            h("span", { className: "junction-blocking-selected-name" }, 
                                junctions.find(j => j.entity.Index === selectedJunction.Index && j.entity.Version === selectedJunction.Version)?.name 
                                || `Entity ${selectedJunction.Index}:${selectedJunction.Version}`)
                        )
                    ),

                    // Search
                    h("div", { className: "junction-blocking-section" },
                        h("input", {
                            type: "text",
                            className: "junction-blocking-search",
                            placeholder: text.search,
                            value: search,
                            onChange: e => setSearch(e.target.value)
                        })
                    ),

                    // Junction list
                    h("div", { className: "junction-blocking-section" },
                        h("div", { className: "junction-blocking-list-header" },
                            h("span", { className: "junction-blocking-col-name" }, text.junctionName),
                            h("span", { className: "junction-blocking-col-mode" }, text.mode),
                            h("span", { className: "junction-blocking-col-status" }, text.enabled)
                        ),
                        junctions.length === 0 ? 
                            h("div", { className: "junction-blocking-empty" }, text.noJunctions) :
                            junctions.map(junction => h(JunctionRow, {
                                key: `${junction.entity.Index}-${junction.entity.Version}`,
                                junction,
                                isSelected: selectedJunction && selectedJunction.Index === junction.entity.Index && selectedJunction.Version === junction.entity.Version,
                                onSelect: handleSelect,
                                onModeChange: mode => handleModeChange(junction.entity, mode)
                            }))
                    )
                )
            )
        ))
    );
}

// Helper functions
function keepInside(coordinate, size, available) {
    const space = Math.max(0, available - size);
    const margin = Math.min(8, space / 2);
    return Math.max(margin, Math.min(coordinate, space - margin));
}

function fitPosition(left, top, bounds, width, height) {
    if (![left, top, bounds.width, bounds.height, width, height].every(Number.isFinite) ||
        bounds.width <= 0 || bounds.height <= 0 || width <= 0 || height <= 0) return null;
    return { left: keepInside(left, bounds.width, width), top: keepInside(top, bounds.height, height) };
}

function samePosition(a, b) {
    return !!a && Math.abs(a.left - b.left) <= .1 && Math.abs(a.top - b.top) <= .1;
}

export const hasCSS = true;

export default function register(registry) {
    registry.append("GameTopLeft", ToolbarButton);
    registry.append("Game", JunctionBlockingPanel);
    console.log("[JunctionBlockingUI] Registered toolbar icon and panel.");
}