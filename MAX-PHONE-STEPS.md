# Scaled America Unity — Cloud Build From Your Phone 📱☁️
GitHub's computers build it. Your slow computer does nothing. ~30-45 min first setup, builds 20-40 min.

## 1. GitHub account + repo
1. github.com → Sign up (free)
2. + → New repository → name: `scaled-america-unity` → **Public** (free Actions minutes) → Create

## 2. Get project into repo — pick one
**Easiest: Muse pushes for you.** Tell Muse the repo link. Muse will ask for a GitHub token through the secure vault page (never paste token/password in chat). Muse pushes all files including `.github/workflows/`.
**Phone-only upload:** repo → Add file → Upload files. ⚠️ Limits: 25MB/file, 100 files at once, folders/.github hidden folder upload is painful on iPhone — that's why Muse-push is recommended.

## 3. Unity license (free Personal)
1. id.unity.com → create free Unity account, verify email
2. GitHub repo → **Actions** tab → "Get Unity activation file (.alf)" → **Run workflow** → wait ~5 min → open run → download artifact `Unity_v2022.3.20f1.alf` (zip, unzip on phone Files app)
3. license.unity3d.com/manual → sign in → upload .alf → choose **Unity Personal** → "I don't use Unity in a professional capacity" → download **.ulf** license file
4. Open .ulf in Files/text editor, copy ALL its text

## 4. Add secrets (never in chat)
Repo → Settings → Secrets and variables → Actions → New repository secret, three times:
- `UNITY_LICENSE` = paste whole .ulf text
- `UNITY_EMAIL` = your Unity account email
- `UNITY_PASSWORD` = your Unity account password

## 5. Build
Actions → "Build WebGL (itch.io)" → Run workflow → wait 20-40 min → green check → download artifact **ScaledAmerica-WebGL**

## 6. Play link on itch.io
1. itch.io → register (free) → Create new project: Scaled America Road Trip, Kind: HTML
2. Zip the *contents* of the WebGL build folder (index.html at zip root) → upload → tick "This file will be played in the browser" → embed 1280×720, fullscreen on, mobile friendly on
3. Save & view page = your Unity play link 🎮 Paste text/tags/cover from the itch pack in the zip.

## Honest limits
- First build often fails on license/secret typos — screenshot the red Actions log to Muse.
- Unity project hasn't been run in the editor yet; first cloud build is also first compile test. Errors → Muse fixes code, push again.
- Public repo = anyone can see code. Private repo = limited free Actions minutes.
- WebGL build is heavy: great on computer, slow load on phones. Sites version stays the low-end/everyone version.
- License .ulf is tied to Unity version/account; don't share secrets.
