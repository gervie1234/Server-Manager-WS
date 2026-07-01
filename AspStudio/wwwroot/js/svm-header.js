(function () {
  "use strict";

  var root = document.querySelector("[data-svm-header]");
  var userElement = document.querySelector("[data-svm-user-display]");
  if (!root || !userElement) {
    return;
  }

  var frameSeparator = String.fromCharCode(30);
  var stateUrl = root.getAttribute("data-state-url");
  var markReadUrl = root.getAttribute("data-mark-read-url");
  var markAllReadUrl = root.getAttribute("data-mark-all-read-url");
  var hubUrl = root.getAttribute("data-hub-url");
  var searchInput = document.querySelector("[data-svm-search-input]");
  var searchResults = document.querySelector("[data-svm-search-results]");
  var notificationList = document.querySelector("[data-svm-notification-list]");
  var alertCount = document.querySelector("[data-svm-alert-count]");
  var status = document.querySelector("[data-svm-status]");
  var searchTimer = null;
  var hubSocket = null;
  var hubInvocationId = 0;
  var hubPending = {};

  function getValue(obj, camelName, pascalName) {
    if (!obj) {
      return null;
    }

    if (Object.prototype.hasOwnProperty.call(obj, camelName)) {
      return obj[camelName];
    }

    return obj[pascalName];
  }

  function escapeHtml(value) {
    return String(value || "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;")
      .replace(/'/g, "&#039;");
  }

  function antiforgeryToken() {
    var input = document.querySelector("input[name='__RequestVerificationToken']");
    return input ? input.value : "";
  }

  function post(url, values) {
    var body = new URLSearchParams(values || {});
    var token = antiforgeryToken();

    if (token) {
      body.set("__RequestVerificationToken", token);
    }

    return fetch(url, {
      method: "POST",
      credentials: "same-origin",
      headers: {
        "Content-Type": "application/x-www-form-urlencoded; charset=UTF-8",
        "RequestVerificationToken": token
      },
      body: body.toString()
    }).then(function (response) {
      return response.json();
    });
  }

  function renderState(data) {
    var displayName = getValue(data, "userDisplayName", "UserDisplayName");
    var count = getValue(data, "unreadAlertCount", "UnreadAlertCount") || 0;
    var statusText = getValue(data, "statusText", "StatusText") || "Online";
    var statusIconClass = getValue(data, "statusIconClass", "StatusIconClass") || "fa fa-circle text-success";
    var notifications = getValue(data, "notifications", "Notifications") || [];

    if (displayName) {
      userElement.textContent = displayName;
    }

    if (status) {
      status.innerHTML = '<i class="' + escapeHtml(statusIconClass) + '"></i><span>' + escapeHtml(statusText) + "</span>";
    }

    if (alertCount) {
      alertCount.textContent = count > 99 ? "99+" : count;
      alertCount.classList.toggle("d-none", count <= 0);
    }

    renderNotifications(notifications);
  }

  function renderNotifications(items) {
    if (!notificationList) {
      return;
    }

    if (!items.length) {
      notificationList.innerHTML = '<div class="svm-empty-state">No notifications yet.</div>';
      return;
    }

    notificationList.innerHTML = items.map(function (item) {
      var id = getValue(item, "id", "Id");
      var severity = getValue(item, "severity", "Severity") || "Information";
      var iconClass = getValue(item, "iconClass", "IconClass") || "fa fa-circle-info text-info";
      var description = getValue(item, "description", "Description") || "";
      var timestamp = getValue(item, "timestampText", "TimestampText") || "";
      var isRead = getValue(item, "isRead", "IsRead");
      var readClass = isRead ? "" : " is-unread";
      var markRead = id && !isRead
        ? '<button type="button" class="svm-mark-read" data-svm-mark-read="' + id + '">Mark as Read</button>'
        : "";

      return '' +
        '<div class="svm-notification-item' + readClass + '">' +
          '<div class="svm-notification-icon-box"><i class="' + escapeHtml(iconClass) + '"></i></div>' +
          '<div class="svm-notification-body">' +
            '<div class="svm-notification-title">' + escapeHtml(severity) + '</div>' +
            '<div class="svm-notification-desc">' + escapeHtml(description) + '</div>' +
            '<div class="svm-notification-time">' + escapeHtml(timestamp) + '</div>' +
            markRead +
          '</div>' +
        '</div>';
    }).join("");
  }

  function refreshState() {
    if (!stateUrl) {
      return;
    }

    fetch(stateUrl, { credentials: "same-origin" })
      .then(function (response) {
        if (!response.ok) {
          throw new Error("State request failed");
        }

        return response.json();
      })
      .then(renderState)
      .catch(function () {
      });
  }

  function renderSearchResults(items) {
    if (!searchResults) {
      return;
    }

    if (!items.length) {
      searchResults.innerHTML = '<div class="svm-empty-state">No results found.</div>';
      searchResults.classList.add("show");
      return;
    }

    searchResults.innerHTML = items.map(function (item) {
      var category = getValue(item, "category", "Category") || "";
      var title = getValue(item, "title", "Title") || "";
      var description = getValue(item, "description", "Description") || "";
      var url = getValue(item, "url", "Url") || "#";
      var iconClass = getValue(item, "iconClass", "IconClass") || "fa fa-search";

      return '' +
        '<a class="svm-search-item" href="' + escapeHtml(url) + '">' +
          '<span class="svm-search-icon-box"><i class="' + escapeHtml(iconClass) + '"></i></span>' +
          '<span class="min-width-0">' +
            '<span class="svm-search-title d-block">' + escapeHtml(title) + '</span>' +
            '<span class="svm-search-meta d-block">' + escapeHtml(category) + ' - ' + escapeHtml(description) + '</span>' +
          '</span>' +
        '</a>';
    }).join("");
    searchResults.classList.add("show");
  }

  function runSearch() {
    if (!searchInput || !searchResults) {
      return;
    }

    var term = searchInput.value.trim();
    var url = searchInput.getAttribute("data-search-url");

    if (term.length < 2) {
      searchResults.innerHTML = '<div class="svm-empty-state">Type at least 2 characters.</div>';
      searchResults.classList.toggle("show", term.length > 0);
      return;
    }

    searchResults.innerHTML = '<div class="svm-empty-state">Searching...</div>';
    searchResults.classList.add("show");

    searchViaSignalR(term)
      .then(renderSearchResults)
      .catch(function () {
        return searchViaHttp(url, term).then(renderSearchResults);
      })
      .catch(function () {
        searchResults.innerHTML = '<div class="svm-empty-state">Search is unavailable right now.</div>';
      });
  }

  function searchViaSignalR(term) {
    if (!hubSocket || hubSocket.readyState !== WebSocket.OPEN) {
      return Promise.reject(new Error("Hub is not connected"));
    }

    hubInvocationId += 1;
    var invocationId = String(hubInvocationId);

    return new Promise(function (resolve, reject) {
      var timeout = setTimeout(function () {
        delete hubPending[invocationId];
        reject(new Error("Hub search timed out"));
      }, 8000);

      hubPending[invocationId] = {
        resolve: function (value) {
          clearTimeout(timeout);
          resolve(value);
        },
        reject: function (error) {
          clearTimeout(timeout);
          reject(error);
        }
      };

      hubSocket.send(JSON.stringify({
        type: 1,
        invocationId: invocationId,
        target: "SearchHeader",
        arguments: [term]
      }) + frameSeparator);
    });
  }

  function searchViaHttp(url, term) {
    return fetch(url + "?term=" + encodeURIComponent(term), { credentials: "same-origin" })
      .then(function (response) {
        return response.json();
      });
  }

  function handleHubMessage(data) {
    data.split(frameSeparator).forEach(function (frame) {
      if (!frame) {
        return;
      }

      var message = JSON.parse(frame);
      if (message.type === 3 && message.invocationId && hubPending[message.invocationId]) {
        if (message.error) {
          hubPending[message.invocationId].reject(new Error(message.error));
        } else {
          hubPending[message.invocationId].resolve(message.result || []);
        }

        delete hubPending[message.invocationId];
        return;
      }

      if (message.type === 1 &&
          (message.target === "serverStatsUpdated" || message.target === "headerStateChanged")) {
        refreshState();
      }
    });
  }

  function connectHub() {
    if (!hubUrl || !window.WebSocket) {
      return;
    }

    fetch(hubUrl + "/negotiate?negotiateVersion=1", {
      method: "POST",
      credentials: "same-origin"
    })
      .then(function (response) {
        return response.json();
      })
      .then(function (negotiate) {
        var url = new URL(hubUrl, window.location.origin);
        url.protocol = window.location.protocol === "https:" ? "wss:" : "ws:";
        url.searchParams.set("id", negotiate.connectionToken || negotiate.connectionId);

        var socket = new WebSocket(url.toString());
        socket.onopen = function () {
          hubSocket = socket;
          socket.send(JSON.stringify({ protocol: "json", version: 1 }) + frameSeparator);
        };
        socket.onmessage = function (event) {
          handleHubMessage(event.data);
        };
        socket.onclose = function () {
          hubSocket = null;
          Object.keys(hubPending).forEach(function (key) {
            hubPending[key].reject(new Error("Hub connection closed"));
            delete hubPending[key];
          });
          setTimeout(connectHub, 5000);
        };
      })
      .catch(function () {
        setTimeout(connectHub, 5000);
      });
  }

  if (searchInput) {
    searchInput.addEventListener("input", function () {
      clearTimeout(searchTimer);
      searchTimer = setTimeout(runSearch, 300);
    });

    document.addEventListener("click", function (event) {
      if (searchResults && !event.target.closest("[data-svm-search-form]")) {
        searchResults.classList.remove("show");
      }
    });
  }

  document.addEventListener("click", function (event) {
    var markReadButton = event.target.closest("[data-svm-mark-read]");
    if (markReadButton) {
      event.preventDefault();
      post(markReadUrl, { id: markReadButton.getAttribute("data-svm-mark-read") }).then(renderState);
      return;
    }

    var markAllButton = event.target.closest("[data-svm-mark-all-read]");
    if (markAllButton) {
      event.preventDefault();
      post(markAllReadUrl).then(renderState);
    }
  });

  refreshState();
  connectHub();
})();
