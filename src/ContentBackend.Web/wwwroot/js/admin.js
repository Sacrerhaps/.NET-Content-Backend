// Admin, small progressive-enhancement helpers, kept out of the markup
// so the admin pages carry no inline script and the strict CSP (script-src without
// 'unsafe-inline') holds across the whole site.
(() => {
    "use strict";

    // Copy-to-clipboard buttons (media library "copy URL").
    document.querySelectorAll("[data-copy]").forEach((button) => {
        button.addEventListener("click", async () => {
            try {
                await navigator.clipboard.writeText(button.getAttribute("data-copy") || "");
                const original = button.textContent;
                button.textContent = "Copied";
                window.setTimeout(() => { button.textContent = original; }, 1200);
            } catch {
                // Clipboard unavailable (insecure context); ignore silently.
            }
        });
    });

    // Confirm before a destructive form submits, replacing the old inline onsubmit
    // handlers. Without JS the form still submits, the confirm is a courtesy, and
    // every destructive action is a POST guarded by antiforgery anyway.
    document.querySelectorAll("form[data-confirm]").forEach((form) => {
        form.addEventListener("submit", (event) => {
            if (!window.confirm(form.getAttribute("data-confirm") || "Are you sure?")) {
                event.preventDefault();
            }
        });
    });

    // Image fields: live preview, inline upload (posts to the page's UploadImage handler
    // and fills the field with the returned URL), and a pick-from-library grid. Without JS
    // the plain path input still works. A page may carry more than one of these (a cover
    // and a banner, say), so each is wired independently against its own subtree.
    (function initImagePickers() {
        document.querySelectorAll("[data-image-field]").forEach(initImagePicker);
    })();

    function initImagePicker(root) {
        const input = root.querySelector("[data-image-input]");
        const preview = root.querySelector("[data-image-preview]");
        const status = root.querySelector("[data-image-status]");
        const fileInput = root.querySelector("[data-image-upload]");
        const libToggle = root.querySelector("[data-image-library-toggle]");
        const library = root.querySelector("[data-image-library]");
        const clearBtn = root.querySelector("[data-image-clear]");
        if (!input || !preview) {
            return;
        }

        function renderPreview() {
            const url = (input.value || "").trim();
            preview.textContent = "";
            if (url) {
                const img = document.createElement("img");
                img.src = url;
                img.alt = "";
                preview.appendChild(img);
            } else {
                const span = document.createElement("span");
                span.className = "muted";
                span.textContent = "Preview";
                preview.appendChild(span);
            }
        }
        function setUrl(url) {
            input.value = url;
            renderPreview();
        }

        input.addEventListener("input", renderPreview);
        clearBtn && clearBtn.addEventListener("click", () => { setUrl(""); if (status) status.textContent = ""; });
        libToggle && library && libToggle.addEventListener("click", () => { library.hidden = !library.hidden; });
        root.querySelectorAll("[data-image-pick]").forEach((btn) => {
            btn.addEventListener("click", () => {
                setUrl(btn.getAttribute("data-image-pick") || "");
                if (library) library.hidden = true;
            });
        });

        fileInput && fileInput.addEventListener("change", async () => {
            const file = fileInput.files && fileInput.files[0];
            if (!file) {
                return;
            }
            const token = document.querySelector('input[name="__RequestVerificationToken"]');
            if (status) status.textContent = "Uploading...";
            try {
                const data = new FormData();
                data.append("file", file);
                if (token) {
                    data.append("__RequestVerificationToken", token.value);
                }
                const res = await fetch(location.pathname + "?handler=UploadImage", { method: "POST", body: data });
                // Dosya sunucunun istek sinirini asarsa yanit JSON degil, bir hata
                // sayfasidir; res.json() patlar ve kullanici "Yukleme basarisiz" gorup
                // dosyayi kucultmeyi denerdi. 413 tek gercek sebeptir, adiyla soyle.
                if (res.status === 413) {
                    if (status) status.textContent = "The file is too large and the server refused it. Choose a smaller image.";
                    fileInput.value = "";
                    return;
                }
                const json = await res.json();
                if (json.ok) {
                    setUrl(json.url);
                    if (status) status.textContent = "Uploaded: " + (json.name || "");
                } else if (status) {
                    status.textContent = json.error || "Upload failed.";
                }
            } catch {
                if (status) status.textContent = "Upload failed.";
            }
            fileInput.value = "";
        });
    }

    // Translation screen: count the photographs the text carries as it is typed.
    //
    // The server can only report what was already saved, but the warning talks about what
    // saving WILL do ("if you save like this those images will not show"). Without this the
    // translator deletes a marker, saves, is redirected, and only meets the warning on the
    // next visit. The two patterns below are the JavaScript twins of TextBlocks.ImageUrl;
    // if that regex changes, change these with it.
    const IMG_MARKER = /^\[(?:image|img)\s*:\s*\S+?\s*\]$/i;
    const IMG_BARE = /^(?:\/|https?:\/\/)\S+\.(?:jpe?g|png|webp|gif|avif)$/i;

    function countBodyImages(text) {
        return (text || "")
            .replace(/\r\n/g, "\n")
            .split("\n")
            .map((line) => line.trim())
            .filter((line) => line.length > 0 && (IMG_MARKER.test(line) || IMG_BARE.test(line)))
            .length;
    }

    // Ayni canli sayim, bolum basliklari icin. TextBlocks yalnizca tam "## " onekini
    // baslik sayiyor, bu yuzden buradaki kural da onunla birebir ayni olmali.
    function countBodyHeadings(text) {
        return (text || "")
            .replace(/\r\n/g, "\n")
            .split("\n")
            .map((line) => line.trim())
            .filter((line) => line.startsWith("## ") && line.slice(3).trim().length > 0)
            .length;
    }

    document.querySelectorAll("[data-hdrguard]").forEach((root) => {
        const targetId = root.getAttribute("data-target");
        const textarea = targetId ? document.getElementById(targetId) : null;
        const chip = root.querySelector("[data-hdrguard-chip]");
        if (!textarea || !chip) {
            return;
        }
        const source = Number.parseInt(chip.getAttribute("data-hdrguard-source") || "0", 10);
        const countOut = root.querySelector("[data-hdrguard-count]");
        const warn = root.querySelector("[data-hdrguard-warn]");
        const missingOut = root.querySelector("[data-hdrguard-missing]");

        function refresh() {
            const written = textarea.value.trim().length > 0;
            const found = countBodyHeadings(textarea.value);
            const missing = Math.max(0, source - found);
            const drops = written && missing > 0;
            if (countOut) countOut.textContent = String(found);
            chip.classList.toggle("chip--warn", drops);
            chip.classList.toggle("chip--muted", !drops);
            if (missingOut) missingOut.textContent = String(missing);
            if (warn) warn.style.display = drops ? "" : "none";
        }

        textarea.addEventListener("input", refresh);
        refresh();
    });

    document.querySelectorAll("[data-imgguard]").forEach((root) => {
        const targetId = root.getAttribute("data-target");
        const textarea = targetId ? document.getElementById(targetId) : null;
        const chip = root.querySelector("[data-imgguard-chip]");
        if (!textarea || !chip) {
            return;
        }
        const source = Number.parseInt(chip.getAttribute("data-imgguard-source") || "0", 10);
        const countOut = root.querySelector("[data-imgguard-count]");
        const warn = root.querySelector("[data-imgguard-warn]");
        const missingOut = root.querySelector("[data-imgguard-missing]");
        const hint = root.querySelector("[data-imgguard-hint]");

        function refresh() {
            const written = textarea.value.trim().length > 0;
            const found = countBodyImages(textarea.value);
            const missing = Math.max(0, source - found);
            // An untouched field is not a loss: the page falls back to the default text, images and all.
            const drops = written && missing > 0;
            if (countOut) countOut.textContent = String(found);
            chip.classList.toggle("chip--warn", drops);
            chip.classList.toggle("chip--muted", !drops);
            if (missingOut) missingOut.textContent = String(missing);
            if (warn) warn.style.display = drops ? "" : "none";
            if (hint) hint.style.display = !drops && !written ? "" : "none";
        }

        // The insert-image tool dispatches an input event after it writes, so one listener
        // covers both typing and inserting.
        textarea.addEventListener("input", refresh);
        refresh();
    });

    // Insert-image-into-body tool: uploads or picks an image and drops a
    // "[image: url]" placeholder at the caret of the target textarea. On the public
    // page that line renders as an inline figure, separate from the cover image.
    // A form may hold one of these per body field (the translation screen holds one for
    // every translatable body), so each is wired against its own subtree and its own
    // textarea. Wiring only the first one meant every tool but the top one did nothing.
    (function initBodyImageInserts() {
        document.querySelectorAll("[data-body-images]").forEach(initBodyImageInsert);
    })();

    function initBodyImageInsert(tool) {
        const targetId = tool.getAttribute("data-target");
        const textarea = targetId ? document.getElementById(targetId) : null;
        if (!textarea) {
            return;
        }
        const status = tool.querySelector("[data-bodyimg-status]");
        const fileInput = tool.querySelector("[data-bodyimg-upload]");
        const libToggle = tool.querySelector("[data-bodyimg-library-toggle]");
        const lib = tool.querySelector("[data-bodyimg-lib]");

        function insertImage(url) {
            if (!url) {
                return;
            }
            const marker = "[image: " + url + "]";
            const value = textarea.value;
            const start = typeof textarea.selectionStart === "number" ? textarea.selectionStart : value.length;
            const end = typeof textarea.selectionEnd === "number" ? textarea.selectionEnd : value.length;
            const before = value.slice(0, start);
            const after = value.slice(end);
            // Put the marker on its own paragraph (blank line before/after as needed).
            const lead = before.length === 0 || before.endsWith("\n\n") ? "" : before.endsWith("\n") ? "\n" : "\n\n";
            const tail = after.length === 0 || after.startsWith("\n\n") ? "" : after.startsWith("\n") ? "\n" : "\n\n";
            const chunk = lead + marker + tail;
            textarea.value = before + chunk + after;
            const caret = before.length + chunk.length;
            textarea.focus();
            textarea.setSelectionRange(caret, caret);
            // Setting .value in script fires no input event, so anything watching this
            // textarea (the translation screen's image counter) would never hear about it.
            textarea.dispatchEvent(new Event("input", { bubbles: true }));
        }

        libToggle && lib && libToggle.addEventListener("click", () => { lib.hidden = !lib.hidden; });
        tool.querySelectorAll("[data-bodyimg-pick]").forEach((btn) => {
            btn.addEventListener("click", () => {
                insertImage(btn.getAttribute("data-bodyimg-pick") || "");
                if (lib) lib.hidden = true;
                if (status) status.textContent = "Metne eklendi.";
            });
        });

        fileInput && fileInput.addEventListener("change", async () => {
            const file = fileInput.files && fileInput.files[0];
            if (!file) {
                return;
            }
            const token = document.querySelector('input[name="__RequestVerificationToken"]');
            if (status) status.textContent = "Uploading...";
            try {
                const data = new FormData();
                data.append("file", file);
                if (token) {
                    data.append("__RequestVerificationToken", token.value);
                }
                const res = await fetch(location.pathname + "?handler=UploadImage", { method: "POST", body: data });
                // Dosya sunucunun istek sinirini asarsa yanit JSON degil, bir hata
                // sayfasidir; res.json() patlar ve kullanici "Yukleme basarisiz" gorup
                // dosyayi kucultmeyi denerdi. 413 tek gercek sebeptir, adiyla soyle.
                if (res.status === 413) {
                    if (status) status.textContent = "The file is too large and the server refused it. Choose a smaller image.";
                    fileInput.value = "";
                    return;
                }
                const json = await res.json();
                if (json.ok) {
                    insertImage(json.url);
                    if (status) status.textContent = "Metne eklendi.";
                } else if (status) {
                    status.textContent = json.error || "Upload failed.";
                }
            } catch {
                if (status) status.textContent = "Upload failed.";
            }
            fileInput.value = "";
        });
    }

    // Product facts: the editor types "Label: Value" lines and the detail page prints each
    // one as a card. A line without a colon has no label there, which used to be visible
    // only on the published page, so the panel previews the split and flags the lines that
    // come out without a label. Kept in step with TextBlocks.Facts on the server. Without JS
    // the block stays hidden and the plain textarea still posts: this is a convenience.
    (function initFactsPreviews() {
        document.querySelectorAll("[data-facts-preview]").forEach(initFactsPreview);
    })();

    function initFactsPreview(box) {
        const targetId = box.getAttribute("data-target");
        const textarea = targetId ? document.getElementById(targetId) : null;
        const rows = box.querySelector("[data-facts-rows]");
        if (!textarea || !rows) {
            return;
        }

        function parse(text) {
            return text.replace(/\r\n/g, "\n").split("\n")
                .map((line) => line.trim())
                .filter((line) => line.length > 0)
                .map((line) => {
                    const idx = line.indexOf(":");
                    if (idx < 0) {
                        return { label: "", value: line, note: "No colon: printed without a label." };
                    }
                    const label = line.slice(0, idx).trim();
                    const value = line.slice(idx + 1).trim();
                    if (value.length > 0) {
                        return { label: label, value: value, note: label.length > 0 ? "" : "Empty label: only the value is printed." };
                    }
                    if (label.length > 0) {
                        return { label: "", value: label, note: "No value: printed without a label." };
                    }
                    return { label: "", value: "", note: "Empty line: not printed on the page." };
                });
        }

        function render() {
            const facts = parse(textarea.value || "");
            rows.textContent = "";
            box.hidden = facts.length === 0;
            facts.forEach((fact) => {
                const card = document.createElement("div");
                card.style.cssText = "flex:1 1 190px;border:1px solid var(--line);border-radius:10px;padding:0.5rem 0.7rem;background:var(--admin-panel);";
                const label = document.createElement("span");
                label.style.cssText = "display:block;min-height:1em;font-size:0.66rem;text-transform:uppercase;letter-spacing:0.12em;color:var(--muted);";
                label.textContent = fact.label;
                const value = document.createElement("span");
                value.style.cssText = "display:block;font-size:0.9rem;";
                value.textContent = fact.value;
                card.appendChild(label);
                card.appendChild(value);
                if (fact.note) {
                    card.style.borderColor = "rgba(180, 71, 43, 0.45)";
                    const note = document.createElement("p");
                    note.className = "aerror";
                    note.style.cssText = "margin:0.3rem 0 0;font-size:0.72rem;";
                    note.textContent = fact.note;
                    card.appendChild(note);
                }
                rows.appendChild(card);
            });
        }

        textarea.addEventListener("input", render);
        render();
    }
})();
