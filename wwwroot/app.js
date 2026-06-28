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
  
  // Register Service Worker and fetch notifications setup
  await initializePwaPush();
  await loadActiveAlarms();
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
  });

  tabUp.addEventListener('click', () => {
    tabUp.classList.add('active');
    tabDown.classList.remove('active');
    selectedDirection = 'Up';
    renderStops();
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
    card.innerHTML = `
      <div class="alarm-info">
        <h3>Route ${alarm.routeNo}</h3>
        <p>
          <svg viewBox="0 0 24 24" width="12" height="12" stroke="currentColor" stroke-width="2" fill="none"><path d="M21 10c0 7-9 13-9 13s-9-6-9-13a9 9 0 0 1 18 0z"></path><circle cx="12" cy="10" r="3"></circle></svg>
          Stop: ${alarm.stopName} (${alarm.direction})
        </p>
        <p>
          <svg viewBox="0 0 24 24" width="12" height="12" stroke="currentColor" stroke-width="2" fill="none"><rect x="3" y="4" width="18" height="18" rx="2" ry="2"></rect><line x1="16" y1="2" x2="16" y2="6"></line><line x1="8" y1="2" x2="8" y2="6"></line><line x1="3" y1="10" x2="21" y2="10"></line></svg>
          Alert Limit: <= ${alarm.stopsAwayThreshold} stops away
        </p>
        <span class="time">${alarm.commuteWindowStart} - ${alarm.commuteWindowEnd}</span>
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
