
(() => {
    const form = document.getElementById("experiment-quiz-form");

    if (!form || !form.dataset.attemptToken) {
        return;
    }

    const button = document.getElementById("quiz-submit");
    const oldTarget = document.getElementById("old-submit-target");
    const error = document.getElementById("quiz-client-error");
    const radios = [...form.querySelectorAll('input[type="radio"]')];
    const questionNames = [...new Set(radios.map(input => input.name))];
    const temporaryDemo = form.dataset.demo === "true";
    const storageKey = `experiment-metrics:${form.dataset.attemptToken}`;

    // performance.now() đo khoảng thời gian, không phụ thuộc
    // vào ngày giờ hệ thống của máy người dùng.
    const pageStart = performance.now();

// Chỉ đo thời gian khi các mốc thuộc cùng một lần tải trang.
let timingValid = true;
let hadSavedState = false;
let state = {
        allQuestionsAnsweredElapsedMilliseconds: null,
        submitStartedElapsedMilliseconds: null,
        oldSubmitLocationClickCount: 0,
        incompleteSubmitCount: 0
    };

    try {
        const saved = JSON.parse((temporaryDemo ? null : sessionStorage.getItem(storageKey)));

        if (saved && typeof saved === "object") {
            hadSavedState = true;
            timingValid = false;
            const answeredElapsed =
                saved.allQuestionsAnsweredElapsedMilliseconds;

            state.allQuestionsAnsweredElapsedMilliseconds =
                Number.isSafeInteger(answeredElapsed) &&
                answeredElapsed >= 0
                    ? answeredElapsed
                    : null;

            const submitElapsed =
                saved.submitStartedElapsedMilliseconds;

            state.submitStartedElapsedMilliseconds =
                Number.isSafeInteger(submitElapsed) &&
                submitElapsed >= 0
                    ? submitElapsed
                    : null;

            for (const name of [
                "oldSubmitLocationClickCount",
                "incompleteSubmitCount"
            ]) {
                if (
                    Number.isSafeInteger(saved[name]) &&
                    saved[name] >= 0
                ) {
                    state[name] = saved[name];
                }
            }
        }
    } catch {
        // Vẫn tiếp tục hoạt động nếu sessionStorage không khả dụng.
    }

    function elapsedMilliseconds() {
        return Math.round(performance.now() - pageStart);
    }

    function persist() {
        try {
            !temporaryDemo && sessionStorage.setItem(storageKey, JSON.stringify(state));
        } catch {
            // Không làm gián đoạn việc học.
        }
    }

    function answeredAll() {
        return questionNames.length > 0 &&
            questionNames.every(name =>
                radios.some(input =>
                    input.name === name && input.checked
                )
            );
    }

    function markAnsweredAll() {
        if (
            answeredAll() &&
            state.allQuestionsAnsweredElapsedMilliseconds === null
        ) {
            state.allQuestionsAnsweredElapsedMilliseconds =
                elapsedMilliseconds();

            persist();
        }
    }

    async function saveMetrics() {
        const body = new URLSearchParams();

        body.set("attemptToken", form.dataset.attemptToken);

        body.set(
            "oldSubmitLocationClickCount",
            String(state.oldSubmitLocationClickCount)
        );

        body.set(
            "incompleteSubmitCount",
            String(state.incompleteSubmitCount)
        );

        if (
            state.allQuestionsAnsweredElapsedMilliseconds !== null
        ) {
            body.set(
                "allQuestionsAnsweredElapsedMilliseconds",
                String(
                    state.allQuestionsAnsweredElapsedMilliseconds
                )
            );
        }

        if (state.submitStartedElapsedMilliseconds !== null) {
            body.set(
                "submitStartedElapsedMilliseconds",
                String(state.submitStartedElapsedMilliseconds)
            );
        }

        const antiForgery = form.querySelector(
            'input[name="__RequestVerificationToken"]'
        );

        if (antiForgery) {
            body.set("__RequestVerificationToken", antiForgery.value);
        }

        const response = await fetch(form.dataset.metricsUrl, {
            method: "POST",
            credentials: "same-origin",
            body,
            keepalive: true
        });

        if (!response.ok) {
            throw new Error("Không lưu được dữ liệu thao tác.");
        }
    }

    function saveInBackground() {
        saveMetrics().catch(() => {
            // Giữ dữ liệu trong sessionStorage để thử gửi lại.
        });
    }

    form.addEventListener("change", () => {
        markAnsweredAll();
        persist();
        saveInBackground();
        if (temporaryDemo) logEventInBackground("answer_changed");
    });

    async function logEvent(eventType) {
        if (!temporaryDemo) return;
        if (!form.dataset.eventUrl) {
            console.error("Thiếu URL API LogEvent.");
            return;
        }

        const body = new URLSearchParams();
        const eventId = crypto.randomUUID();

        body.set("attemptToken", form.dataset.attemptToken);
        body.set("eventId", eventId);
        body.set("eventType", eventType);

        if (
            timingValid &&
            Number.isSafeInteger(
                state.submitStartedElapsedMilliseconds
            ) &&
            state.submitStartedElapsedMilliseconds !== null
        ) {
            body.set(
                "clientElapsedMilliseconds",
                String(state.submitStartedElapsedMilliseconds)
            );
        } else if (timingValid) {
            body.set(
                "clientElapsedMilliseconds",
                String(elapsedMilliseconds())
            );
        }

        body.set(
            "layoutState",
            form.dataset.moveSubmit === "true"
                ? "submit_moved"
                : "submit_fixed"
        );

        const antiForgery = form.querySelector(
            'input[name="__RequestVerificationToken"]'
        );

        if (antiForgery) {
            body.set("__RequestVerificationToken", antiForgery.value);
        }

        const response = await fetch(form.dataset.eventUrl, {
            method: "POST",
            credentials: "same-origin",
            body,
            keepalive: true
        });

        if (!response.ok) {
            throw new Error(
                `Không lưu được event ${eventType}. HTTP ${response.status}`
            );
        }
    }

   
function logEventInBackground(eventType) {
    logEvent(eventType).catch(eventError => {
        console.error(
            `Experiment event logging failed: ${eventType}`,
            eventError
        );
    });
}

// Đặt bên ngoài hàm logEventInBackground.
if (hadSavedState) {
    logEventInBackground("page_refresh");
}


    // Cho phép tự xử lý validation để đếm mỗi lần Submit thiếu
    // đúng một lần.
    form.noValidate = true;

    let submitting = false;

    form.addEventListener("submit", async event => {
        event.preventDefault();

        if (submitting) {
            return;
        }

        if (!form.checkValidity()) {
            state.incompleteSubmitCount++;
            persist();
            saveInBackground();
            if (temporaryDemo) logEventInBackground("incomplete_submit");
            form.reportValidity();
            return;
        }

        markAnsweredAll();

        submitting = true;

        if (button) {
            button.disabled = true;
        }

        if (error) {
            error.hidden = true;
        }

        try {
            state.submitStartedElapsedMilliseconds =
                elapsedMilliseconds();

            persist();

            // Lỗi metrics không được chặn việc nộp bài.
            try {
                await saveMetrics();
            } catch (metricsError) {
                console.error(
                    "Experiment metrics save failed.",
                    metricsError
                );
            }

            if (temporaryDemo) {
                try { await logEvent("submit_started"); }
                catch (eventError) { console.error("Experiment event logging failed.", eventError); }
            }
            // Gửi form chấm bài mà không kích hoạt lại submit handler.
            HTMLFormElement.prototype.submit.call(form);
        } catch (submitError) {
            submitting = false;

            if (button) {
                button.disabled = false;
            }

            if (error) {
                error.textContent =
                    "Chưa thể nộp bài. Hãy kiểm tra kết nối và thử lại.";
                error.hidden = false;
            }

            console.error("Quiz submission failed.", submitError);
        }
    });

    if (oldTarget && form.dataset.moveSubmit === "true" && button) {
        function matchButtonSize() {
            const bounds = button.getBoundingClientRect();

            oldTarget.style.width = `${bounds.width}px`;
            oldTarget.style.height = `${bounds.height}px`;
        }

        matchButtonSize();
        window.addEventListener("resize", matchButtonSize);

        oldTarget.addEventListener("click", () => {
            state.oldSubmitLocationClickCount++;
            persist();
            saveInBackground();
            if (temporaryDemo) logEventInBackground("wrong_target_click");
        });
    }
})();
