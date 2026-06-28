// Service Worker for MTC Commute Alert PWA
const CACHE_NAME = 'commute-alert-cache-v1';
const ASSETS = [
  '/',
  '/index.html',
  '/css/style.css',
  '/app.js',
  '/manifest.json',
  'https://fonts.googleapis.com/css2?family=Outfit:wght@300;400;600;700&display=swap'
];

// Install Event: cache static shell assets for offline availability
self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE_NAME).then((cache) => {
      return cache.addAll(ASSETS);
    }).then(() => self.skipWaiting())
  );
});

// Activate Event: clean up obsolete cache versions
self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys().then((keys) => {
      return Promise.all(
        keys.map((key) => {
          if (key !== CACHE_NAME) {
            return caches.delete(key);
          }
        })
      );
    }).then(() => self.clients.claim())
  );
});

// Fetch Event: network-first strategy for offline caching support
self.addEventListener('fetch', (event) => {
  // Only cache GET requests
  if (event.request.method !== 'GET') return;

  event.respondWith(
    fetch(event.request)
      .then((response) => {
        // Cache clone if response is successful
        if (response.status === 200) {
          const resClone = response.clone();
          caches.open(CACHE_NAME).then((cache) => {
            cache.put(event.request, resClone);
          });
        }
        return response;
      })
      .catch(() => caches.match(event.request))
  );
});

// Push Event: triggers when server delivers a VAPID encrypted push payload
self.addEventListener('push', (event) => {
  if (!event.data) {
    console.log('Push event received with no data payload.');
    return;
  }

  try {
    const payload = event.data.json();
    const title = payload.title || 'MTC Bus Alert';
    
    const options = {
      body: payload.body || 'Your bus is approaching!',
      icon: 'https://cdn-icons-png.flaticon.com/512/3448/3448339.png',
      badge: 'https://cdn-icons-png.flaticon.com/512/3448/3448339.png',
      vibrate: [200, 100, 200, 100, 400],
      data: {
        url: payload.url || '/index.html'
      },
      actions: [
        { action: 'track', title: 'Open Tracker' },
        { action: 'close', title: 'Dismiss' }
      ],
      tag: payload.tag || 'mtc-bus-alert',
      renotify: true
    };

    const showNotificationPromise = self.registration.showNotification(title, options);
    
    // Broadcast notification content to active browser clients/tabs for in-app alert rendering
    const broadcastPromise = self.clients.matchAll({ type: 'window', includeUncontrolled: true })
      .then((clients) => {
        clients.forEach((client) => {
          client.postMessage({
            type: 'BUS_ALERT',
            title: title,
            body: options.body,
            url: options.data.url
          });
        });
      });

    event.waitUntil(
      Promise.all([showNotificationPromise, broadcastPromise])
    );
  } catch (err) {
    console.error('Error rendering push notification: ', err);
  }
});

// Notification Click Event: handles user tapping the lockscreen popup
self.addEventListener('notificationclick', (event) => {
  const action = event.action;
  const notification = event.notification;
  notification.close();

  if (action === 'close') return;

  // Open web app page and redirect to the target tracking link
  const targetUrl = notification.data?.url || '/index.html';

  event.waitUntil(
    clients.matchAll({ type: 'window', includeUncontrolled: true }).then((windowClients) => {
      // If a window client is already open, navigate and focus it
      for (let client of windowClients) {
        if (client.url.includes(location.origin) && 'navigate' in client) {
          client.navigate(targetUrl);
          return client.focus();
        }
      }
      // Otherwise, open a new browser window
      if (clients.openWindow) {
        return clients.openWindow(targetUrl);
      }
    })
  );
});
