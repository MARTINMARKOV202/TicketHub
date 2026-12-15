// TicketHub – клиентска логика.
// Всичко е в този файл (без inline скриптове), за да работи строгата Content-Security-Policy.
(function () {
    "use strict";

    // Потвърждение преди изпращане на форми с атрибут data-confirm (изтриване, деактивиране и др.).
    document.addEventListener("submit", function (e) {
        var form = e.target;
        if (form instanceof HTMLFormElement && form.dataset.confirm) {
            if (!window.confirm(form.dataset.confirm)) {
                e.preventDefault();
            }
        }
    });

    // Бързо попълване на демо акаунт на страницата за вход.
    document.querySelectorAll("[data-demo-email]").forEach(function (btn) {
        btn.addEventListener("click", function () {
            var email = document.getElementById("Email");
            var password = document.getElementById("Password");
            if (email) { email.value = btn.dataset.demoEmail; }
            if (password) { password.value = "Demo123!"; password.focus(); }
        });
    });

    // Брояч на символите в текстово поле.
    document.querySelectorAll("[data-counter-for]").forEach(function (counter) {
        var field = document.getElementById(counter.dataset.counterFor);
        var max = parseInt(counter.dataset.max, 10);
        if (!field) { return; }
        var update = function () {
            counter.textContent = field.value.length + " / " + max;
            counter.classList.toggle("text-danger", field.value.length > max);
        };
        field.addEventListener("input", update);
        update();
    });

    // Показва SLA сроковете за избрания приоритет.
    var prioritySelect = document.querySelector("#ticket-form #PriorityId");
    var priorityHelp = document.getElementById("priority-help");
    if (prioritySelect && priorityHelp) {
        var defaultHelp = priorityHelp.textContent;
        var showSla = function () {
            var option = prioritySelect.options[prioritySelect.selectedIndex];
            priorityHelp.textContent = option && option.dataset.sla ? "SLA: " + option.dataset.sla : defaultHelp;
        };
        prioritySelect.addEventListener("change", showSla);
        showSla();
    }

    // Обновяване на броя непрочетени известия на всяка минута.
    var badge = document.getElementById("notification-count");
    if (badge) {
        setInterval(function () {
            fetch("/Notifications/UnreadCount", { credentials: "same-origin" })
                .then(function (r) { return r.ok ? r.json() : null; })
                .then(function (data) {
                    if (!data) { return; }
                    badge.textContent = data.count;
                    badge.classList.toggle("d-none", data.count === 0);
                })
                .catch(function () { });
        }, 60000);
    }
})();
