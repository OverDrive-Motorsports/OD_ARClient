# Core

Central point for backend communication and global services. Contains **no
business logic related to gameplay or UI**: Core knows how to talk to the
server, never what the application does with the data (that's
[Logic](../../Logic/Doc/README.md)'s job).

```
Core/
├── Network/    Gateway client (below)
├── Resources/  ODApiConfig.asset — git-ignored local connection settings
└── Services/   Global services (ODTime, ODPassthroughBlur)
```

## Network

Talks to the OverDrive gateway (`OD_Backend/gateway`, routes in
`gateway/ROUTES.md`). Everything is `async`/`await` and stays on Unity's main
thread, so callers can touch the scene right after an `await`.

- `ODApiConfig` — gateway and auth-service URLs (Editor / headset),
  championship code, request timeout, download stall timeout, live polling
  period. Loaded from `Core/Resources/ODApiConfig.asset`: create it with
  *Assets > Create > Overdrive > API Config*.
- `ODApiClient` — `UnityWebRequest` + Newtonsoft.
  - `Get<T>` parses the JSON on a worker thread (no frame drop on large
    bodies); a 404 or an empty body returns `default`.
  - `Download` streams a body straight into a file (`DownloadHandlerFile`),
    reports the bytes received, can be cancelled, and gives up after
    `downloadStallSeconds` without data rather than on a fixed timeout.
  - Every failure becomes an `ODApiException`: `Kind` (Unreachable /
    Unauthorized / HttpError / InvalidResponse), `StatusCode`, and `Code`,
    the backend's error code (`UPSTREAM_UNAVAILABLE`, `SESSION_NOT_FOUND`...).
- `ODBackendApi` — one typed method per route the app uses, returning DTOs
  exactly as the backend sends them (`Data/DTO`). Nothing else.

## User authentication

- `ODAuthService`: email/password `/login`, session restore through `/refresh`,
  JWT expiry and one shared refresh for concurrent 401s. Each API request is
  retried at most once; logout discards late responses. No password is saved.
- `ODAuthStorage`: Quest sessions use AES/GCM with a non-exportable AndroidKeyStore
  key. Editor/other platforms keep sessions in memory only; there is no plaintext
  fallback. Restoring a Quest session requires a successful backend refresh.
- `ODAuthGate` locks the main menu, wrist navigation, TV and circuit windows until
  authenticated. `ODLoginView` provides masked input and uses Meta's native system
  keyboard through TMP/TouchScreenKeyboard, with no custom keyboard in the scene.
  The Profile sign-out action locks these windows again.
- The sign-in window also offers **Create account** (username, email, password,
  confirmation) through the existing auth-service `POST /register` endpoint.
  New passwords require 8 characters and at most 72 UTF-8 bytes; existing accounts
  keep their current login rules. Successful registration opens a normal user session.
  Duplicate emails remain on the locked form with a sign-in suggestion.
- Input fields retain edits on keyboard cancellation, avoid automatic select-all,
  and defer focus changes until TMP has closed the previous keyboard. Password
  visibility changes retain the text and caret; final native text is captured before submission.
- The authentication form waits for tracked head placement before becoming visible.
  Its visual centre is placed in front of the headset, independent of the canvas pivot.
  It stays fixed between Meta/OpenXR recenter or tracking-reacquisition events;
  login/registration resizing does not shift its centre.
- Meta owns keyboard placement and input modes. Surface Keyboard and Touchpad
  must be available/enabled in the headset's Experimental settings; the Unity
  app does not force that mode or place its own keyboard on a table. Validate
  both floating overlay input and surface input on the target headset.
- Default auth service: port 3001; gateway: port 3000. `editorAuthBaseUrl` and
  `deviceAuthBaseUrl` may override this (including a proxy prefix). Use the backend
  version accepting auth-service JWTs, and HTTPS outside local development.
- The old `authToken` field is not used. JSON requests and replay downloads use
  the user JWT and the same bounded refresh policy; health probes stay public.
- Google sign-in uses the auth-service OAuth flow, not a Google SDK or a shared
  gateway token. The browser URL comes from `GET /oauth/providers/google/authorize`
  after checking `GET /oauth/providers`. The app keeps state + PKCE verifier only
  in memory and sends `{code, state, codeVerifier}` to `POST /oauth/google/login`.
  The resulting backend session uses the same storage, refresh and access gate.
- A missing linked account (`OAUTH_ACCOUNT_NOT_FOUND`) offers an explicit
  **Create account with Google** retry. It obtains a fresh authorization before
  `/oauth/google/register`; a consumed code is never reused. This does not
  silently link a Google identity to an existing password account.

### Google deployment prerequisite (not yet supplied)

The backend `Dev` has the OAuth endpoints but no callback page. Configure its
`GOOGLE_OAUTH_CLIENT_ID`, `GOOGLE_OAUTH_CLIENT_SECRET` and
`GOOGLE_OAUTH_REDIRECT_URL` on the server, never in Unity. The redirect URL must
match the Google web client's registered HTTPS URL. It must serve a callback page
which forwards **only** `code` + `state` (or `error` + `state`) to
`overdrive://auth/google?...`, preferably via an explicit **Return to Overdrive**
link. Do not exchange the code in that page: the VR client performs the exchange
through the backend. Do not log query strings, load analytics/third-party content,
cache the page, or expose the PKCE verifier/session tokens there. Use a restrictive
referrer policy. Google does not accept a custom Android scheme as a direct
replacement for the web redirect.

The Android manifest routes the final app link to Unity's `deepLinkActivated`.
The app validates the route, state, lifetime and session generation, ignores
unsolicited/duplicate callbacks and stays locked until backend validation succeeds.
Users can cancel; abandoned attempts expire after ten minutes. An app restart
discards the attempt, so sign-in must restart. There is no Google client secret
or OAuth state persistence in the app. Editor checks can inject the callback, but
the actual HTTPS relay, Google consent and browser-to-Quest return require a
configured backend and headset validation. No new hosted page is deployed here.

The headset reaches the backend through the machine's LAN IP
(`deviceBaseUrl`); plain HTTP is allowed in Player Settings for that.
There is no WebSocket yet: the live state is polled.

## Allowed dependencies

Core can depend on [Data](../../Data/Doc/README.md) (DTOs). It must never
reference UI, Interaction or Logic.
