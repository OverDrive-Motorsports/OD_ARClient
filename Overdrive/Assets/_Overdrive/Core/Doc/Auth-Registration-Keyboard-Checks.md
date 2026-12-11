# Authentication and native-keyboard checks

Branch: `52-feature-add-authentication` (not `auth-hotfix`).
Checked on 11 December 2026 in Unity 6000.6.5f1, in Play mode, against the local
backend through private Tailscale Serve. No device build or installation was performed.

## Automated checks

- 48 input/form checks passed against real TMP fields: Unicode usernames, email
  punctuation, password symbols and spaces, backspace, deferred field navigation,
  repeated focus changes, cancellation without data loss, visibility toggle with
  caret preservation, confirmation mismatch, busy-state locking, duplicate-click
  suppression, mode changes, and Google cancellation.
- 10 backend/UI checks passed: account creation through the form, protected-content
  unlock, password clearing, sign-in with the created account, duplicate-email
  rejection and error message, controls restored after failure, incorrect-password
  rejection, and the original local account still working.
- The temporary test account and its sessions were removed after validation.
- The Android OpenXR Meta Quest feature now enables the system keyboard. The
  Oculus configuration and overlay-keyboard manifest declaration are also present.

The form uses Meta's native keyboard, not an application-drawn keyboard. The
editor harness sends events to TMP; it does not simulate or certify the Horizon OS overlay.

## Login placement follow-up

- 37 placement checks passed in Play mode: visual centring with different pivots,
  head yaw/pitch/roll, transformed parents, delayed placement, simulated origin
  changes, coalesced recenter events, reopening, and unscaled time.
- The real login form is centred 1.15 m in front of the current head pose, with
  zero lateral offset. Switching between login and registration preserves its centre.
- An already visible locked form does not reposition on authentication state changes.
  Ordinary head movement and input-focus changes do not make it follow the user.
- Five additional checks passed through the real backend: rejected login stays
  locked without moving the form, successful login hides it, and signing out
  waits for a new centred placement before showing it again.
- Initial visibility waits for usable position/rotation tracking, with no arbitrary
  timeout fallback. Meta recenter, OpenXR origin changes, remounting and tracking
  reacquisition request a fresh placement after poses settle.
- Physical Meta-button recentering remains to be validated in the Quest. Editor
  simulations do not validate native runtime event delivery.

## Required physical Quest checks

Install a build from this branch, keep the backend and Tailscale running, then:

1. With controllers, open email, enter an address containing `.`, `+`, `_` and `@`,
   correct characters in the middle, close the keyboard, and reopen the same field.
2. Repeat with hand tracking, including near touch and ray/pinch selection.
3. Use Done to move from username to email to password to confirmation. No value
   should be lost and no keyboard should overlap or immediately close its successor.
4. Toggle Show/Hide while editing a password; text and caret should be preserved.
5. Dismiss the keyboard with Back/Cancel. Reopen the field and verify the edits remain.
6. Submit a deliberately mismatched confirmation, then correct only that field.
7. Create a test account, sign out, sign in, then try the same email in Create account.
   Failed requests must leave all protected content locked and re-enable the form.
8. Repeat keyboard opening and field changes at least ten times; include temporarily
   removing the headset and returning to the app.
9. If Surface Keyboard is available and enabled in Horizon OS, repeat steps 1–8
   with the keyboard on a table. Placement and availability are managed by Meta OS.
10. Launch while looking in several directions, then hold the Meta recenter button.
    The form should settle directly in front of you, stay upright and remain fixed
    while you turn your head. Opening the keyboard or switching form mode must not
    cause a sideways jump. Repeat after removing and putting the headset back on.

The physical overlay, controller/hand interaction, and Surface Keyboard have not
yet been validated for this revision. The connected Quest was asleep during the checks.
