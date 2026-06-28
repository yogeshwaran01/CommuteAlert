// Micro-SaaS PWA CommuteAlert Client App
const API_BASE = '/api';

// Generate or fetch a persistent random User ID saved in LocalStorage
let userId = localStorage.getItem('commute_alert_user_id');
if (!userId) {
  userId = 'usr_' + Math.random().toString(36).substring(2, 15) + Math.random().toString(36).substring(2, 15);
  localStorage.setItem('commute_alert_user_id', userId);
}

// Global UI State
let activeRoute = null;       // Currently selected route details
let selectedStop = null;      // Currently selected stop details
let selectedDirection = 'Down'; // Currently active direction (Up/Down)
let pushSubscription = null;  // Browser's Web Push Subscription object
let vapidPublicKey = null;    // Public key fetched from backend
let activeVehicles = [];      // Currently running vehicles on the selected route
let modalActiveVehicle = null;// Vehicle being configured in the modal

// DOM Elements
const routeSearchInput = document.getElementById('route-search');
const suggestionsBox = document.getElementById('route-suggestions');
const stopsSection = document.getElementById('stops-section');
const metaRouteNo = document.getElementById('meta-route-no');
const metaRouteName = document.getElementById('meta-route-name');
const tabUp = document.getElementById('tab-up');
const tabDown = document.getElementById('tab-down');
const stopsList = document.getElementById('stops-list');

const configSection = document.getElementById('config-section');
const selectedStopLabel = document.getElementById('selected-stop-label');
const thresholdSlider = document.getElementById('threshold-slider');
const thresholdValLabel = document.getElementById('threshold-val');
const windowStartInput = document.getElementById('window-start');
const windowEndInput = document.getElementById('window-end');
const btnSubscribe = document.getElementById('btn-subscribe');

const alarmsContainer = document.getElementById('alarms-container');
const btnTestPush = document.getElementById('btn-test-push');
const pwaStatusIndicator = document.getElementById('pwa-status');

// Page Load Lifecycle
window.addEventListener('DOMContentLoaded', async () => {
  setupThresholdSlider();
  setupDirectionTabs();
  setupRouteSearch();
  setupSubscriptionTrigger();
  setupDiagnosticTest();
  setupModal();

  // Bind back button for tracker section
  document.getElementById('btn-tracker-back').addEventListener('click', () => {
    stopLiveTracking();
  });
  
  // Register Service Worker and fetch notifications setup
  await initializePwaPush();
  await loadActiveAlarms();

  // Check URL query parameters for live vehicle tracking redirection
  const urlParams = new URLSearchParams(window.location.search);
  const trackVehicleId = urlParams.get('track');
  if (trackVehicleId) {
    startLiveTracking(parseInt(trackVehicleId));
  }
});

// Slider helper
function setupThresholdSlider() {
  thresholdSlider.addEventListener('input', (e) => {
    const val = e.target.value;
    thresholdValLabel.textContent = `${val} stop${val > 1 ? 's' : ''} away`;
  });
}

// Direction Tabs setup
function setupDirectionTabs() {
  tabDown.addEventListener('click', () => {
    tabDown.classList.add('active');
    tabUp.classList.remove('active');
    selectedDirection = 'Down';
    renderStops();
    if (activeRoute) {
      renderActiveVehicles(activeVehicles);
    }
  });

  tabUp.addEventListener('click', () => {
    tabUp.classList.add('active');
    tabDown.classList.remove('active');
    selectedDirection = 'Up';
    renderStops();
    if (activeRoute) {
      renderActiveVehicles(activeVehicles);
    }
  });
}

// Route Autocomplete Search
function setupRouteSearch() {
  let searchTimeout = null;

  routeSearchInput.addEventListener('input', (e) => {
    const query = e.target.value.trim();
    clearTimeout(searchTimeout);

    if (query.length < 2) {
      suggestionsBox.classList.add('hidden');
      return;
    }

    // Debounce to avoid hitting the server on every keystroke
    searchTimeout = setTimeout(async () => {
      try {
        const response = await fetch(`${API_BASE}/mtc/stops?routeNumber=${encodeURIComponent(query)}`);
        if (!response.ok) throw new Error('Route search failed');
        
        const routes = await response.json();
        renderSuggestions(routes);
      } catch (err) {
        console.error(err);
      }
    }, 300);
  });

  // Hide suggestions dropdown when user clicks outside
  document.addEventListener('click', (e) => {
    if (e.target !== routeSearchInput && e.target !== suggestionsBox) {
      suggestionsBox.classList.add('hidden');
    }
  });
}

// Render Suggestions Dropdown list
function renderSuggestions(routes) {
  suggestionsBox.innerHTML = '';
  
  if (!routes || routes.length === 0) {
    suggestionsBox.classList.add('hidden');
    return;
  }

  routes.forEach((route) => {
    const div = document.createElement('div');
    div.className = 'suggestion-item';
    div.innerHTML = `
      <span class="suggestion-route-no">${route.routeNo}</span>
      <span class="suggestion-route-name">${route.routeName}</span>
    `;
    div.addEventListener('click', () => {
      selectRoute(route);
    });
    suggestionsBox.appendChild(div);
  });

  suggestionsBox.classList.remove('hidden');
}

// Select Suggestion
function selectRoute(route) {
  activeRoute = route;
  routeSearchInput.value = route.routeNo;
  suggestionsBox.classList.add('hidden');

  metaRouteNo.textContent = route.routeNo;
  metaRouteName.textContent = route.routeName;
  
  // Set tab buttons text to terminal names
  const downStops = route.downStops || [];
  const upStops = route.upStops || [];

  if (downStops.length > 0) {
    tabDown.textContent = `To ${downStops[downStops.length - 1].stationName}`;
    tabDown.classList.remove('hidden');
  } else {
    tabDown.classList.add('hidden');
  }

  if (upStops.length > 0) {
    tabUp.textContent = `To ${upStops[upStops.length - 1].stationName}`;
    tabUp.classList.remove('hidden');
  } else {
    tabUp.classList.add('hidden');
  }

  // Default to first active tab
  if (downStops.length > 0) {
    tabDown.click();
  } else if (upStops.length > 0) {
    tabUp.click();
  }

  stopsSection.classList.remove('hidden');
  configSection.classList.add('hidden'); // Hide configuration until stop is clicked

  // Fetch active vehicles on the route variation
  activeVehicles = [];
  fetchActiveVehicles(route.routeParentId);
}

// Render timeline stops
function renderStops() {
  stopsList.innerHTML = '';
  const stops = selectedDirection === 'Down' ? activeRoute.downStops : activeRoute.upStops;

  if (!stops || stops.length === 0) {
    stopsList.innerHTML = '<div class="empty-state"><p>No stops available in this direction.</p></div>';
    return;
  }

  stops.forEach((stop, idx) => {
    const div = document.createElement('div');
    div.className = 'stop-timeline-item';
    div.textContent = `${idx + 1}. ${stop.stationName}`;
    
    if (selectedStop && selectedStop.stationId === stop.stationId) {
      div.classList.add('selected');
    }

    div.addEventListener('click', () => {
      // Highlight stop
      document.querySelectorAll('.stop-timeline-item').forEach(el => el.classList.remove('selected'));
      div.classList.add('selected');
      selectStop(stop);
    });

    stopsList.appendChild(div);
  });
}

// Select Stop
function selectStop(stop) {
  selectedStop = stop;
  selectedStopLabel.textContent = stop.stationName;
  configSection.classList.remove('hidden');
  
  // Re-render vehicles to update proximity calculations instantly
  renderActiveVehicles(activeVehicles);
  
  // Smooth scroll into view
  configSection.scrollIntoView({ behavior: 'smooth' });
}

// Initialize Service Worker & Web Push Subscription
async function initializePwaPush() {
  if (!('serviceWorker' in navigator) || !('PushManager' in window)) {
    console.warn('Web Push is not supported by this browser.');
    updatePwaStatus(false, 'Unsupported Device');
    return;
  }

  try {
    // Register Service Worker
    const registration = await navigator.serviceWorker.register('/sw.js');
    console.log('Service Worker registered successfully:', registration.scope);

    // Fetch VAPID Public key from the C# backend
    const vapidRes = await fetch(`${API_BASE}/alerts/vapid-public-key`);
    if (!vapidRes.ok) throw new Error('VAPID key query failed');
    const { publicKey } = await vapidRes.json();
    vapidPublicKey = publicKey;

    // Check existing push subscription
    pushSubscription = await registration.pushManager.getSubscription();

    // If we have an existing subscription, but the VAPID key changed, we MUST re-subscribe!
    const savedVapidKey = localStorage.getItem('subscribed_vapid_public_key');
    if (pushSubscription && savedVapidKey !== vapidPublicKey) {
      console.log('VAPID key changed. Re-subscribing...');
      await pushSubscription.unsubscribe();
      pushSubscription = null;
      localStorage.removeItem('subscribed_vapid_public_key');
    }
    
    if (pushSubscription) {
      updatePwaStatus(true, 'Alert Engine Connected');
      btnTestPush.disabled = false;
    } else {
      updatePwaStatus(false, 'Notifications Enabled');
    }
  } catch (err) {
    console.error('Error initializing Web Push:', err);
    updatePwaStatus(false, 'Error Connecting');
  }
}

// Update Status indicators
function updatePwaStatus(connected, text) {
  const dot = pwaStatusIndicator.querySelector('.status-dot');
  const txt = pwaStatusIndicator.querySelector('.status-text');
  
  if (connected) {
    dot.className = 'status-dot green';
    txt.textContent = text;
  } else {
    dot.className = 'status-dot red';
    txt.textContent = text;
  }
}

// Request permissions & subscribe browser push manager
async function getOrRegisterPushSubscription() {
  if (pushSubscription) return pushSubscription;

  // Request browser permission
  const permission = await Notification.requestPermission();
  if (permission !== 'granted') {
    throw new Error('Notification permissions denied.');
  }

  const registration = await navigator.serviceWorker.ready;
  
  // Convert URL-safe VAPID Base64 public key to UInt8 array (required by PushManager)
  const convertedPublicKey = urlB64ToUint8Array(vapidPublicKey);

  // Subscribe push manager
  pushSubscription = await registration.pushManager.subscribe({
    userVisibleOnly: true,
    applicationServerKey: convertedPublicKey
  });

  localStorage.setItem('subscribed_vapid_public_key', vapidPublicKey);

  updatePwaStatus(true, 'Alert Engine Connected');
  btnTestPush.disabled = false;
  return pushSubscription;
}

// Trigger alert subscription
function setupSubscriptionTrigger() {
  btnSubscribe.addEventListener('click', async () => {
    if (!activeRoute || !selectedStop) return;

    btnSubscribe.disabled = true;
    btnSubscribe.textContent = 'Subscribing...';

    try {
      // 1. Ensure browser push subscription is registered
      const sub = await getOrRegisterPushSubscription();
      
      // Extract keys and auth buffers and encode to Base64
      const p256dh = btoa(String.fromCharCode.apply(null, new Uint8Array(sub.getKey('p256dh'))));
      const auth = btoa(String.fromCharCode.apply(null, new Uint8Array(sub.getKey('auth'))));

      // 2. Build backend subscription payload
      const alertSub = {
        userId: userId,
        routeId: activeRoute.routeParentId,
        routeNo: activeRoute.routeNo,
        routeName: activeRoute.routeName,
        stopId: selectedStop.stationId,
        stopName: selectedStop.stationName,
        direction: selectedDirection,
        stopsAwayThreshold: parseInt(thresholdSlider.value),
        commuteWindowStart: windowStartInput.value,
        commuteWindowEnd: windowEndInput.value,
        enabled: true,
        pushEndpoint: sub.endpoint,
        pushP256dh: p256dh,
        pushAuth: auth
      };

      // 3. POST subscription details to C# API
      const response = await fetch(`${API_BASE}/alerts/subscribe`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(alertSub)
      });

      if (!response.ok) throw new Error('Alarm registration failed');

      console.log('Commute Alert alarm activated.');
      
      // Reset config panel view
      configSection.classList.add('hidden');
      alert('Alarm Activated! We will notify you when your bus is approaching.');
      
      await loadActiveAlarms();
    } catch (err) {
      console.error(err);
      alert('Error: ' + err.message);
    } finally {
      btnSubscribe.disabled = false;
      btnSubscribe.innerHTML = `
        <svg viewBox="0 0 24 24" width="18" height="18" stroke="currentColor" stroke-width="2" fill="none"><path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9"></path><path d="M13.73 21a2 2 0 0 1-3.46 0"></path></svg>
        Activate Commute Alarm
      `;
    }
  });
}

// Load and render user alarms
async function loadActiveAlarms() {
  try {
    const res = await fetch(`${API_BASE}/alerts?userId=${userId}`);
    if (!res.ok) throw new Error('Failed to load active alarms.');
    
    const alarms = await res.json();
    renderAlarmsList(alarms);
  } catch (err) {
    console.error(err);
  }
}

// Render active alarms cards list
function renderAlarmsList(alarms) {
  alarmsContainer.innerHTML = '';

  if (!alarms || alarms.length === 0) {
    alarmsContainer.innerHTML = `
      <div class="empty-state">
        <svg viewBox="0 0 24 24" width="36" height="36" stroke="currentColor" stroke-width="2" fill="none"><circle cx="12" cy="12" r="10"></circle><line x1="12" y1="8" x2="12" y2="12"></line><line x1="12" y1="16" x2="12.01" y2="16"></line></svg>
        <p>No commute alarms active. Find a route and stop above to configure your first notification.</p>
      </div>
    `;
    return;
  }

  alarms.forEach((alarm) => {
    const card = document.createElement('div');
    card.className = 'alarm-card';
    
    // Customize details badge based on specific bus target
    const busDetails = alarm.vehicleNumber 
      ? `<span class="badge" style="background: rgba(129, 140, 248, 0.15); color: #c7d2fe; border-color: rgba(129, 140, 248, 0.3); margin-left: auto;">Bus ${alarm.vehicleNumber}</span>`
      : '<span class="badge" style="background: rgba(243, 244, 246, 0.05); color: var(--text-secondary); border-color: rgba(255,255,255,0.05); margin-left: auto;">Any Bus</span>';
      
    // Trigger Threshold label text
    let limitText = '';
    if (alarm.triggerType === 'Time') {
      limitText = `Limit: <= ${alarm.minutesThreshold} minutes away`;
    } else {
      limitText = `Limit: <= ${alarm.stopsAwayThreshold} stop${alarm.stopsAwayThreshold !== 1 ? 's' : ''} away`;
    }

    const typeIcon = alarm.triggerType === 'Time' 
      ? `<svg viewBox="0 0 24 24" width="12" height="12" stroke="currentColor" stroke-width="2" fill="none" style="margin-right: 4px; vertical-align: middle;"><circle cx="12" cy="12" r="10"></circle><polyline points="12 6 12 12 16 14"></polyline></svg>`
      : `<svg viewBox="0 0 24 24" width="12" height="12" stroke="currentColor" stroke-width="2" fill="none" style="margin-right: 4px; vertical-align: middle;"><rect x="3" y="4" width="18" height="18" rx="2" ry="2"></rect><line x1="16" y1="2" x2="16" y2="6"></line><line x1="8" y1="2" x2="8" y2="6"></line><line x1="3" y1="10" x2="21" y2="10"></line></svg>`;

    card.innerHTML = `
      <div class="alarm-info">
        <div style="display: flex; align-items: center; justify-content: space-between; margin-bottom: 6px;">
          <h3 style="margin: 0; font-size: 14px;">Route ${alarm.routeNo}</h3>
          ${busDetails}
        </div>
        <p style="margin: 4px 0; font-size: 12px; display: flex; align-items: center; gap: 4px;">
          <svg viewBox="0 0 24 24" width="12" height="12" stroke="currentColor" stroke-width="2" fill="none"><path d="M21 10c0 7-9 13-9 13s-9-6-9-13a9 9 0 0 1 18 0z"></path><circle cx="12" cy="10" r="3"></circle></svg>
          Stop: ${alarm.stopName} (${alarm.direction})
        </p>
        <p style="margin: 4px 0; font-size: 12px; display: flex; align-items: center; color: var(--text-secondary);">
          ${typeIcon}
          <span>${limitText}</span>
        </p>
        ${alarm.isSingleUse 
          ? `<span class="badge" style="background: rgba(248, 113, 113, 0.12); color: #fca5a5; border-color: rgba(248, 113, 113, 0.2); font-size: 9px; padding: 2px 6px;">Single-Use Alert</span>`
          : `<span class="time" style="font-size: 10px; color: var(--text-secondary); opacity: 0.8;">Active Schedule: ${alarm.commuteWindowStart} - ${alarm.commuteWindowEnd}</span>`
        }
      </div>
      <button class="btn-delete" title="Delete Alarm">
        <svg viewBox="0 0 24 24" width="18" height="18" stroke="currentColor" stroke-width="2" fill="none"><polyline points="3 6 5 6 21 6"></polyline><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2"></path><line x1="10" y1="11" x2="10" y2="17"></line><line x1="14" y1="11" x2="14" y2="17"></line></svg>
      </button>
    `;

    // Hook up delete/unsubscribe action
    card.querySelector('.btn-delete').addEventListener('click', async () => {
      if (confirm('Are you sure you want to remove this alarm?')) {
        await deleteAlarm(alarm.id);
      }
    });

    alarmsContainer.appendChild(card);
  });
}

// Delete subscription C# API call
async function deleteAlarm(id) {
  try {
    const res = await fetch(`${API_BASE}/alerts/${id}`, { method: 'DELETE' });
    if (!res.ok) throw new Error('Unsubscribe request failed.');
    await loadActiveAlarms();
  } catch (err) {
    console.error(err);
    alert('Error: ' + err.message);
  }
}

// Setup Diagnostics test notification
function setupDiagnosticTest() {
  btnTestPush.addEventListener('click', async () => {
    if (!pushSubscription) return;

    btnTestPush.disabled = true;
    btnTestPush.textContent = 'Sending...';

    try {
      const p256dh = btoa(String.fromCharCode.apply(null, new Uint8Array(pushSubscription.getKey('p256dh'))));
      const auth = btoa(String.fromCharCode.apply(null, new Uint8Array(pushSubscription.getKey('auth'))));

      const response = await fetch(`${API_BASE}/alerts/test-push`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          endpoint: pushSubscription.endpoint,
          p256dh: p256dh,
          auth: auth
        })
      });

      if (!response.ok) throw new Error('Test push trigger failed');
      console.log('Diagnostic test push sent.');
    } catch (err) {
      console.error(err);
      alert('Diagnostic Test Failed: ' + err.message);
    } finally {
      btnTestPush.disabled = false;
      btnTestPush.textContent = 'Send Test Notification';
    }
  });
}

// VAPID helper conversion: url-safe base64 to UInt8 Array
function urlB64ToUint8Array(base64String) {
  const padding = '='.repeat((4 - base64String.length % 4) % 4);
  const base64 = (base64String + padding)
    .replace(/\-/g, '+')
    .replace(/_/g, '/');

  const rawData = window.atob(base64);
  const outputArray = new Uint8Array(rawData.length);

  for (let i = 0; i < rawData.length; ++i) {
    outputArray[i] = rawData.charCodeAt(i);
  }
  return outputArray;
}

// NEW: Active Vehicles Scraper and Loader
async function fetchActiveVehicles(routeParentId) {
  try {
    const listContainer = document.getElementById('live-vehicles-list');
    listContainer.innerHTML = '<div class="empty-state" style="font-size: 12px; padding: 10px;">Locating active fleet...</div>';

    const response = await fetch(`${API_BASE}/mtc/active-vehicles?routeId=${routeParentId}`);
    if (!response.ok) throw new Error('Active vehicle search failed');

    const vehicles = await response.json();
    activeVehicles = vehicles;
    renderActiveVehicles(activeVehicles);
  } catch (err) {
    console.error('Error fetching active vehicles:', err);
    document.getElementById('live-vehicles-list').innerHTML = '<div class="empty-state" style="font-size: 12px; padding: 10px;">Unable to fetch active buses.</div>';
  }
}

// Render horizontal list cards
function renderActiveVehicles(vehicles) {
  const container = document.getElementById('live-vehicles-list');
  const countBadge = document.getElementById('live-vehicles-count');
  container.innerHTML = '';

  const dirVehicles = vehicles.filter(v => v.direction.toLowerCase() === selectedDirection.toLowerCase());
  countBadge.textContent = `${dirVehicles.length} Running`;

  if (dirVehicles.length === 0) {
    container.innerHTML = '<div class="empty-state" style="font-size: 11px; padding: 10px; width: 100%;">No live buses tracked in this direction.</div>';
    return;
  }

  dirVehicles.forEach((v) => {
    const card = document.createElement('div');
    card.className = 'live-bus-card';

    let stopsAwayText = '';
    let isWarning = false;
    const stops = selectedDirection === 'Down' ? activeRoute.downStops : activeRoute.upStops;
    const vehicleStopIdx = stops.findIndex(s => s.stationId === v.currentStopId);

    if (selectedStop) {
      const targetIdx = stops.findIndex(s => s.stationId === selectedStop.stationId);
      if (targetIdx !== -1 && vehicleStopIdx !== -1) {
        if (vehicleStopIdx <= targetIdx) {
          const stopsAway = targetIdx - vehicleStopIdx;
          const etaMinutes = stopsAway * 3;
          stopsAwayText = stopsAway === 0 
            ? '📍 Reached stop!' 
            : `${stopsAway} stop${stopsAway > 1 ? 's' : ''} away (approx. ${etaMinutes} mins)`;
        } else {
          stopsAwayText = '⚠️ Passed your stop';
          isWarning = true;
        }
      } else {
        stopsAwayText = 'Distance uncalculated';
      }
    } else {
      stopsAwayText = 'Select boarding stop below';
    }

    let color = '#34d399'; // green
    if (isWarning) color = '#f87171'; // red
    else if (!selectedStop) color = '#9ca3af'; // gray

    card.innerHTML = `
      <div class="bus-meta-row">
        <span class="bus-plate">${v.vehicleNumber}</span>
        <span class="bus-type">${v.serviceType || 'Ordinary'}</span>
      </div>
      <div class="bus-location">At: ${v.currentStopName}</div>
      <div class="bus-eta" style="color: ${color}; font-size: 11px; font-weight: 500;">${stopsAwayText}</div>
      <button class="btn-set-alert">Set Alert</button>
    `;

    card.querySelector('.btn-set-alert').addEventListener('click', (e) => {
      e.stopPropagation();
      openSpecificAlertModal(v);
    });

    container.appendChild(card);
  });
}

// Specific Bus modal controllers
function setupModal() {
  const alertModal = document.getElementById('alert-modal');
  const modalClose = document.getElementById('modal-close');
  const triggerTabStops = document.getElementById('trigger-tab-stops');
  const triggerTabTime = document.getElementById('trigger-tab-time');
  const modalStopsThresholdGroup = document.getElementById('modal-stops-threshold-group');
  const modalTimeThresholdGroup = document.getElementById('modal-time-threshold-group');
  const btnModalSubmit = document.getElementById('btn-modal-submit');
  const modalStopsAwaySelect = document.getElementById('modal-stops-away');
  const modalTimeAwaySelect = document.getElementById('modal-time-away');
  const modalBoardingStop = document.getElementById('modal-boarding-stop');

  modalClose.addEventListener('click', () => {
    alertModal.classList.add('hidden');
  });

  // Toggle trigger types tabs
  triggerTabStops.addEventListener('click', () => {
    triggerTabStops.classList.add('active');
    triggerTabTime.classList.remove('active');
    modalStopsThresholdGroup.classList.remove('hidden');
    modalTimeThresholdGroup.classList.add('hidden');
  });

  triggerTabTime.addEventListener('click', () => {
    triggerTabTime.classList.add('active');
    triggerTabStops.classList.remove('active');
    modalTimeThresholdGroup.classList.remove('hidden');
    modalStopsThresholdGroup.classList.add('hidden');
  });

  // Modal subscription handler
  btnModalSubmit.addEventListener('click', async () => {
    if (!modalActiveVehicle || !activeRoute) return;

    btnModalSubmit.disabled = true;
    btnModalSubmit.textContent = 'Activating Alert...';

    try {
      const sub = await getOrRegisterPushSubscription();
      
      const p256dh = btoa(String.fromCharCode.apply(null, new Uint8Array(sub.getKey('p256dh'))));
      const auth = btoa(String.fromCharCode.apply(null, new Uint8Array(sub.getKey('auth'))));

      const boardingStopId = parseInt(modalBoardingStop.value);
      const boardingStopName = modalBoardingStop.options[modalBoardingStop.selectedIndex].text;
      const triggerType = triggerTabStops.classList.contains('active') ? 'Stops' : 'Time';

      const specificSub = {
        userId: userId,
        routeId: activeRoute.routeParentId,
        routeNo: activeRoute.routeNo,
        routeName: activeRoute.routeName,
        stopId: boardingStopId,
        stopName: boardingStopName,
        direction: selectedDirection,
        stopsAwayThreshold: triggerType === 'Stops' ? parseInt(modalStopsAwaySelect.value) : 3,
        minutesThreshold: triggerType === 'Time' ? parseInt(modalTimeAwaySelect.value) : null,
        triggerType: triggerType,
        isSingleUse: true, // Specific vehicle alerts are single-use
        vehicleId: modalActiveVehicle.vehicleId,
        vehicleNumber: modalActiveVehicle.vehicleNumber,
        enabled: true,
        pushEndpoint: sub.endpoint,
        pushP256dh: p256dh,
        pushAuth: auth
      };

      const response = await fetch(`${API_BASE}/alerts/subscribe`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(specificSub)
      });

      if (!response.ok) throw new Error('Alarm registration failed');

      alertModal.classList.add('hidden');
      alert(`✅ Alarm created for Bus ${modalActiveVehicle.vehicleNumber} approaching ${boardingStopName}!`);
      
      await loadActiveAlarms();
    } catch (err) {
      console.error(err);
      alert('Error creating alarm: ' + err.message);
    } finally {
      btnModalSubmit.disabled = false;
      btnModalSubmit.textContent = 'Create Specific Alarm';
    }
  });
}

function openSpecificAlertModal(vehicle) {
  modalActiveVehicle = vehicle;
  
  document.getElementById('modal-bus-plate').textContent = vehicle.vehicleNumber;
  document.getElementById('modal-bus-type').textContent = vehicle.serviceType || 'Ordinary';
  document.getElementById('modal-bus-direction').textContent = `Towards Terminal ${selectedDirection === 'Down' ? 'A' : 'B'}`;
  document.getElementById('modal-bus-current-location').textContent = vehicle.currentStopName;

  // Populate boarding stop options (stops following the vehicle's current position)
  const select = document.getElementById('modal-boarding-stop');
  select.innerHTML = '';
  
  const stops = selectedDirection === 'Down' ? activeRoute.downStops : activeRoute.upStops;
  const vehicleStopIdx = stops.findIndex(s => s.stationId === vehicle.currentStopId);
  const availableStops = vehicleStopIdx !== -1 ? stops.slice(vehicleStopIdx) : stops;

  availableStops.forEach((s) => {
    const opt = document.createElement('option');
    opt.value = s.stationId;
    opt.textContent = s.stationName;
    select.appendChild(opt);
  });

  if (selectedStop && availableStops.some(s => s.stationId === selectedStop.stationId)) {
    select.value = selectedStop.stationId;
  }

  // Reset switcher states
  document.getElementById('trigger-tab-stops').click();

  // Reveal modal overlay
  document.getElementById('alert-modal').classList.remove('hidden');
}

// NEW: Premium In-App Toast notification system
function showInAppToast(title, body) {
  let container = document.getElementById('toast-container');
  if (!container) {
    container = document.createElement('div');
    container.id = 'toast-container';
    container.className = 'toast-container';
    document.body.appendChild(container);
  }

  const toast = document.createElement('div');
  toast.className = 'toast-item glass';
  toast.innerHTML = `
    <div class="toast-icon">
      <svg viewBox="0 0 24 24" width="20" height="20" stroke="currentColor" stroke-width="2" fill="none"><rect x="4" y="3" width="16" height="15" rx="2"></rect><line x1="4" y1="13" x2="20" y2="13"></line><line x1="8" y1="3" x2="8" y2="13"></line><line x1="16" y1="3" x2="16" y2="13"></line><path d="M6 18h0a2 2 0 0 1 2 2v1H4v-1a2 2 0 0 1 2-2z"></path><path d="M18 18h0a2 2 0 0 0-2 2v1h4v-1a2 2 0 0 0-2-2z"></path></svg>
    </div>
    <div class="toast-content" style="flex: 1;">
      <h4>${title}</h4>
      <p style="margin: 0; line-height: 1.3;">${body}</p>
    </div>
    <button class="toast-dismiss">&times;</button>
  `;

  // Dismiss on click
  toast.querySelector('.toast-dismiss').addEventListener('click', () => {
    toast.remove();
  });

  container.appendChild(toast);

  // Auto-remove after 8 seconds with micro-animation exit
  setTimeout(() => {
    if (toast.parentNode) {
      toast.style.animation = 'toastExit 0.35s ease forwards';
      setTimeout(() => toast.remove(), 350);
    }
  }, 8000);
}

// Listen to incoming push broadcast events from Service Worker when app is active
if ('serviceWorker' in navigator) {
  navigator.serviceWorker.addEventListener('message', (event) => {
    if (event.data && event.data.type === 'BUS_ALERT') {
      console.log('Received in-app broadcast alert:', event.data);
      showInAppToast(event.data.title, event.data.body);
      
      // Reload alarms lists automatically since single-use alarm might have self-deleted
      loadActiveAlarms();
    }
  });
}

// Global active tracking interval reference
let trackingInterval = null;

// NEW: Start live vehicle tracking view
function startLiveTracking(vehicleId) {
  // Hide main dashboard card containers
  const mainCards = document.querySelectorAll('main.app-content > section:not(#tracker-section)');
  mainCards.forEach(card => card.classList.add('hidden'));

  const tracker = document.getElementById('tracker-section');
  tracker.classList.remove('hidden');

  // Trigger initial telemetry call
  fetchTrackerDetails(vehicleId);

  // Poll server for updates every 15 seconds
  if (trackingInterval) clearInterval(trackingInterval);
  trackingInterval = setInterval(() => {
    fetchTrackerDetails(vehicleId);
  }, 15000);
}

// NEW: Stop live vehicle tracking and clean URL state
function stopLiveTracking() {
  if (trackingInterval) {
    clearInterval(trackingInterval);
    trackingInterval = null;
  }

  // Restore main dashboard cards visibility state
  const mainCards = document.querySelectorAll('main.app-content > section:not(#tracker-section)');
  mainCards.forEach(card => {
    if (card.id === 'stops-section') {
      if (activeRoute) card.classList.remove('hidden');
    } else if (card.id === 'config-section') {
      if (selectedStop) card.classList.remove('hidden');
    } else {
      card.classList.remove('hidden');
    }
  });

  document.getElementById('tracker-section').classList.add('hidden');

  // Clean URL state parameters without forcing full page reload
  window.history.pushState({}, '', '/');
}

// NEW: Query vehicle trip details from .NET Controller
async function fetchTrackerDetails(vehicleId) {
  try {
    const timeline = document.getElementById('tracker-timeline');
    if (!timeline.children.length) {
      timeline.innerHTML = '<div class="empty-state" style="font-size: 12px; padding: 12px;">Querying telemetry...</div>';
    }

    const response = await fetch(`${API_BASE}/mtc/vehicle-trip?vehicleId=${vehicleId}`);
    if (!response.ok) throw new Error('Active vehicle trip details not found');

    const data = await response.json();
    renderTrackerDetails(data);
  } catch (err) {
    console.error(err);
    document.getElementById('tracker-timeline').innerHTML = `<div class="empty-state" style="font-size: 12px; color: #f87171;">Unable to load tracker details: ${err.message}</div>`;
  }
}

// NEW: Parse telemetry records and render stops sequence timeline progress
function renderTrackerDetails(data) {
  const plate = document.getElementById('tracker-plate');
  const route = document.getElementById('tracker-route');
  const ping = document.getElementById('tracker-last-ping');
  const stopVal = document.getElementById('tracker-current-stop');
  const timeline = document.getElementById('tracker-timeline');

  timeline.innerHTML = '';

  const details = data.RouteDetails || [];
  const live = (data.LiveLocation && data.LiveLocation.length > 0) ? data.LiveLocation[0] : null;

  if (details.length === 0) {
    timeline.innerHTML = '<div class="empty-state" style="font-size: 12px;">No active trip stops trace found.</div>';
    return;
  }

  // Populate card header summaries
  const firstDetail = details[0];
  plate.textContent = firstDetail.vehicleregno || firstDetail.busno || 'Live Bus';
  route.textContent = `Route ${firstDetail.routeno || 'MTC'}`;
  
  if (firstDetail.lastupdatedat) {
    ping.textContent = firstDetail.lastupdatedat;
  } else if (live) {
    ping.textContent = new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
  } else {
    ping.textContent = 'Active Now';
  }

  // Determine current stop location name
  let currentStopName = 'In Transit';
  if (live && live.location) {
    currentStopName = live.location;
  } else {
    // Lookup last stop where actual arrival time was clocked
    const lastCovered = [...details].reverse().find(d => d.actual_arrivaltime && d.actual_arrivaltime !== 'null' && d.actual_arrivaltime !== '');
    if (lastCovered) {
      currentStopName = lastCovered.stationname;
    } else {
      currentStopName = firstDetail.stationname;
    }
  }
  stopVal.textContent = currentStopName;

  // Locate the index of current stop in sequence array
  let currentIdx = -1;
  if (live && live.location) {
    currentIdx = details.findIndex(d => d.stationname.toLowerCase() === live.location.toLowerCase());
  }
  if (currentIdx === -1) {
    const nextUncoveredIdx = details.findIndex(d => !d.actual_arrivaltime || d.actual_arrivaltime === 'null' || d.actual_arrivaltime === '');
    currentIdx = nextUncoveredIdx !== -1 ? nextUncoveredIdx - 1 : details.length - 1;
  }

  // Generate sequence items
  details.forEach((d, idx) => {
    const item = document.createElement('div');
    item.className = 'tracker-stop-item';

    let timeText = '';
    let statusClass = 'upcoming';

    if (idx < currentIdx) {
      statusClass = 'passed';
      timeText = d.actual_arrivaltime || 'Passed';
    } else if (idx === currentIdx) {
      statusClass = 'current';
      timeText = d.actual_arrivaltime || 'Arrived';
    } else {
      statusClass = 'upcoming';
      timeText = d.eta ? `ETA: ${d.eta}` : 'Upcoming';
    }

    item.classList.add(statusClass);

    item.innerHTML = `
      <div class="tracker-stop-info" style="display: flex; align-items: center; gap: 6px;">
        <span style="font-weight: 500;">${d.stationname}</span>
        ${statusClass === 'current' ? '<span class="badge" style="background: rgba(99, 102, 241, 0.15); color: #a5b4fc; border: 1px solid rgba(99, 102, 241, 0.2); font-size: 8px; padding: 1px 4px;">At Stop</span>' : ''}
      </div>
      <div class="tracker-stop-time" style="font-size: 11px; opacity: 0.85;">${timeText}</div>
    `;

    timeline.appendChild(item);
  });
}
