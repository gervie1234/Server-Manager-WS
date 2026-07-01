(function () {
  "use strict";

  var root = document.getElementById("serverMonitorDashboard");
  if (!root || !window.Chart) {
    return;
  }

  var hubUrl = root.getAttribute("data-hub-url");
  var reconnectSeconds = parseInt(root.getAttribute("data-reconnect-seconds") || "5", 10);
  var cpuThreshold = parseFloat(root.getAttribute("data-cpu-threshold") || "85");
  var criticalCpuThreshold = parseFloat(root.getAttribute("data-critical-cpu-threshold") || "95");
  var memoryThreshold = parseFloat(root.getAttribute("data-memory-threshold") || "85");
  var diskThreshold = parseFloat(root.getAttribute("data-disk-threshold") || "90");
  var historyLimit = 30;
  var frameSeparator = String.fromCharCode(30);

  var chartContext = document.getElementById("resourceHistoryChart");
  var chart = new Chart(chartContext, {
    type: "line",
    data: {
      labels: [],
      datasets: [
        {
          label: "CPU",
          data: [],
          borderColor: "#1f6bff",
          backgroundColor: "rgba(31, 107, 255, .08)",
          tension: 0.35
        },
        {
          label: "Memory",
          data: [],
          borderColor: "#20c997",
          backgroundColor: "rgba(32, 201, 151, .08)",
          tension: 0.35
        },
        {
          label: "Disk",
          data: [],
          borderColor: "#ff9500",
          backgroundColor: "rgba(255, 149, 0, .08)",
          tension: 0.35
        }
      ]
    },
    options: {
      maintainAspectRatio: false,
      animation: false,
      scales: {
        y: {
          min: 0,
          max: 100,
          ticks: {
            callback: function (value) {
              return value + "%";
            }
          }
        }
      },
      plugins: {
        legend: {
          position: "bottom"
        }
      }
    }
  });

  function getValue(obj, camelName, pascalName) {
    if (!obj) {
      return null;
    }

    if (Object.prototype.hasOwnProperty.call(obj, camelName)) {
      return obj[camelName];
    }

    return obj[pascalName];
  }

  function setText(id, value) {
    var element = document.getElementById(id);
    if (element) {
      element.textContent = value;
    }
  }

  function setPercentCard(id, value, warning, danger) {
    var display = document.getElementById(id);
    var progress = document.getElementById(id + "Progress");
    var badge = document.getElementById(id + "Badge");
    var rounded = Number(value || 0).toFixed(1);

    if (display) {
      display.textContent = rounded + "%";
    }

    if (progress) {
      progress.style.width = Math.min(100, Math.max(0, value || 0)) + "%";
    }

    if (badge) {
      badge.className = "badge " + percentClass(value, warning, danger);
      badge.textContent = value >= danger ? "Critical" : value >= warning ? "Warning" : "Normal";
    }
  }

  function percentClass(value, warning, danger) {
    if (value >= danger) {
      return "bg-danger";
    }

    if (value >= warning) {
      return "bg-warning text-dark";
    }

    return "bg-success";
  }

  function statusClass(status) {
    var normalized = (status || "").toLowerCase();
    if (normalized === "running" || normalized === "started") {
      return "bg-success";
    }

    if (normalized === "stopped" || normalized === "critical" || normalized === "error") {
      return "bg-danger";
    }

    if (normalized === "not installed") {
      return "bg-secondary";
    }

    return "bg-warning text-dark";
  }

  function parseTimeSpan(value) {
    if (!value || typeof value !== "string") {
      return "-";
    }

    var daySplit = value.split(".");
    var days = daySplit.length === 2 ? parseInt(daySplit[0], 10) : 0;
    var time = daySplit.length === 2 ? daySplit[1] : daySplit[0];
    var parts = time.split(":");
    var hours = parseInt(parts[0] || "0", 10);
    var minutes = parseInt(parts[1] || "0", 10);
    var seconds = parseInt((parts[2] || "0").split(".")[0], 10);

    if (days > 0) {
      return days + "d " + hours + "h " + minutes + "m";
    }

    return hours + "h " + minutes + "m " + seconds + "s";
  }

  function updateChart(snapshot) {
    var label = getValue(snapshot, "lastUpdateText", "LastUpdateText") || new Date().toLocaleTimeString();
    chart.data.labels.push(label.split(" ").pop());
    chart.data.datasets[0].data.push(getValue(snapshot, "cpuUsagePercent", "CpuUsagePercent") || 0);
    chart.data.datasets[1].data.push(getValue(snapshot, "memoryUsagePercent", "MemoryUsagePercent") || 0);
    chart.data.datasets[2].data.push(getValue(snapshot, "diskUsagePercent", "DiskUsagePercent") || 0);

    if (chart.data.labels.length > historyLimit) {
      chart.data.labels.shift();
      chart.data.datasets.forEach(function (dataset) {
        dataset.data.shift();
      });
    }

    chart.update();
  }

  function updateDashboard(snapshot) {
    var iisStatus = getValue(snapshot, "iisStatus", "IisStatus") || {};
    var iisStatusText = getValue(iisStatus, "status", "Status") || "Unknown";
    var iisBadge = document.getElementById("iisStatusBadge");

    setPercentCard("cpuUsage", getValue(snapshot, "cpuUsagePercent", "CpuUsagePercent") || 0, cpuThreshold, criticalCpuThreshold);
    setPercentCard("memoryUsage", getValue(snapshot, "memoryUsagePercent", "MemoryUsagePercent") || 0, memoryThreshold, 95);
    setPercentCard("diskUsage", getValue(snapshot, "diskUsagePercent", "DiskUsagePercent") || 0, diskThreshold, 95);
    setText("serverUptime", parseTimeSpan(getValue(snapshot, "uptime", "Uptime")));
    setText("runningProcesses", getValue(snapshot, "runningProcessCount", "RunningProcessCount") || 0);
    setText("runningServices", getValue(snapshot, "runningServiceCount", "RunningServiceCount") || 0);
    setText("lastUpdateTime", getValue(snapshot, "lastUpdateText", "LastUpdateText") || "-");

    if (iisBadge) {
      iisBadge.className = "badge " + statusClass(iisStatusText);
      iisBadge.textContent = iisStatusText;
    }

    updateChart(snapshot);
  }

  function handleMessage(data) {
    data.split(frameSeparator).forEach(function (frame) {
      if (!frame) {
        return;
      }

      var message = JSON.parse(frame);
      if (message.type === 1 && message.target === "serverStatsUpdated" && message.arguments && message.arguments.length) {
        updateDashboard(message.arguments[0]);
      }
    });
  }

  function connect() {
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
          socket.send(JSON.stringify({ protocol: "json", version: 1 }) + frameSeparator);
        };
        socket.onmessage = function (event) {
          handleMessage(event.data);
        };
        socket.onclose = function () {
          setTimeout(connect, reconnectSeconds * 1000);
        };
      })
      .catch(function () {
        setTimeout(connect, reconnectSeconds * 1000);
      });
  }

  connect();
})();
