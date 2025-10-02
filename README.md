# AutoFileSync for N.I.N.A.

AutoFileSync keeps your imaging files safe by syncing them from your NINA PC to:
- a **local** folder (including OneDrive/Dropbox sync folders),
- a **network/share** location, and/or
- **cloud**: Google Drive or OneDrive (via their official APIs).

You can mix and match any combination.

---

## ✨ Features
- **Hands-off sync** when NINA creates/updates files in your chosen source folder.
- **Local copy** to any path (supports environment variables like `%OneDrive%`).
- **OneDrive (Graph API)** upload to a folder under your cloud root (default `/NINA/AutoFileSync`).
- **Google Drive (OAuth)** upload to your My Drive (or a specific folder if you set one).
- Clear **logging**: who you’re signed in as, where files went, and a direct **web link** to each upload.
- Optional **First-Run Checklist** to help you complete setup.

---

## 🚀 Quick Start (GUI—recommended)

1. Open **NINA → Options → Plugins → AutoFileSync**.
2. In **Source**, set the folder you want to monitor (e.g., `Documents\NINA\Targets`).
3. Toggle **Local Copy** (optional) and pick your **Destination**.  
   - You can use env vars like `%OneDrive%`, `%UserProfile%`, or a UNC path like `\\server\share`.
4. Toggle **OneDrive** and/or **Google Drive** (optional):
   - **OneDrive**
     - Paste your **Microsoft App (Client) ID** into **OneDrive Client ID**.
     - (First upload) A browser window opens to sign in. Use the same account you want files to appear under.
   - **Google Drive**
     - Click **Browse** and select your `credentials.json` (Desktop app OAuth).
     - (First upload) A browser window opens to authorize AutoFileSync.
5. Click **Save**.
6. Start creating a file in the source folder (or let NINA do it). You’ll see “New file detected” in the log, followed by local copies and/or cloud uploads.

**Tip:** If the **First-Run Checklist** appears, use it to quickly fix anything missing (Google credentials, OneDrive Client ID, or destination path).

---

## 🔧 What the plugin will ask/need (once)

### OneDrive (Graph API)
- **Client ID** from your Azure App Registration (public client/native app enabled).  
  - Redirect URI should include: `https://login.microsoftonline.com/common/oauth2/nativeclient`
- During the first upload, you’ll be prompted to sign in. Scopes requested:
  - `User.Read`, `Files.ReadWrite`, `offline_access`

### Google Drive
- **credentials.json** for a **Desktop** OAuth client you created in Google Cloud Console.
- During the first upload, you’ll be prompted to sign in. Scope requested:
  - `DriveFile` (read/write on files the app creates)

> You no longer need to manually place `credentials.json` in a specific folder—the GUI picker handles it.

---

## 🗂️ Where files go

- **Local copy:** exactly to the expanded destination path you set (env vars resolved).  
  Example: `%OneDrive%\NINA\AutoFileSync` → `C:\Users\<you>\OneDrive\NINA\AutoFileSync`.

- **OneDrive (API):** under your **cloud** root at  
  `/NINA/AutoFileSync/<filename>` (changeable via **Base Remote Path** in settings).

- **Google Drive:** to **My Drive** by default (or to a folder if you set a parent folder ID in advanced settings).

Each cloud upload logs a **WebUrl**—click it to open the exact file online.

---

## 🔍 Troubleshooting

**I don’t see files in my OneDrive folder on Windows**
- If the **web link** opens the file online, uploads worked. Your **Windows OneDrive desktop app** might be signed into a *different account* than the one you authorized in the browser. Sign the desktop app into the same account.

**“OneDrive client not initialized”**
- Add your **OneDrive Client ID** in the plugin settings. Then try another upload (you’ll be prompted to sign in).

**“Access blocked: app not verified” (Google)**
- In development, your Google OAuth app may not be verified yet. You can proceed via the “Advanced” link during consent (for testing) or complete Google app verification later.

**“At least one client secrets (Installed or Web) should be set” (Google)**
- The file you picked isn’t a valid **Desktop** OAuth `credentials.json`. In Google Cloud Console, create OAuth credentials with **Application type = Desktop app** and download that JSON.

**Nothing is showing up in cloud logs**
- Ensure the **cloud toggle** is turned on in the plugin options and you completed the **browser sign-in** once.
- Check that the **source folder** is correct and that files are actually being created (logs will say “New file detected: …”).

---

## 🧪 Verifying uploads quickly

- In **Options → Plugins → AutoFileSync**, enable OneDrive or Google Drive, then save.
- Drop a tiny `test.txt` into your **Source** folder.
- Watch the NINA log:
  - “New file detected”  
  - “Copied locally: …” *(if enabled)*  
  - “OneDrive uploaded: … Web link: …” *(click it)*  
  - “Google Drive uploaded: … Web link: …”

---

## ⚙️ Advanced / Manual setup (optional)

You can still set things up outside the GUI (useful for CI or manual provisioning):

- **Google Drive**
  - Create a project in Google Cloud Console.
  - Enable **Google Drive API**.
  - Create **OAuth client ID** → **Desktop App** → download `credentials.json`.
  - In the plugin GUI, select the JSON file (or place it where your plugin expects and set the path).

- **OneDrive**
  - In **Azure Portal → App registrations**, create a **Public client/native** app.
  - Record the **Application (client) ID**.  
  - In the plugin GUI, paste this **Client ID**.
  - Ensure redirect URI `https://login.microsoftonline.com/common/oauth2/nativeclient` is present under **Mobile and desktop applications**.

---

## 🔒 Permissions & Privacy

- The plugin requests the minimum scopes needed to upload files you choose.
- Tokens are stored locally on your NINA PC (per standard SDK token cache behavior).
- You can revoke access at any time from your Microsoft/Google account security pages.

---

## 📄 Notes

- The plugin expands environment variables in paths (e.g., `%OneDrive%`, `%UserProfile%`).
- Default OneDrive remote path is `/NINA/AutoFileSync`. You can change it in settings.
- Large files: uploads use simple PUT by default. If you regularly sync very large FITS/RAW files and see failures, consider enabling **resumable uploads** (if/when exposed in advanced settings).

---

## 🆘 Need help?

- Enable **AutoFileSync** logging and share the relevant lines:  
  - “OneDrive user: … / Drive type: … / Web link: …”  
  - “Google Drive user: … / Web link: …”
- Common fixes: same account across desktop & browser, correct Client ID, valid Desktop credentials.json.
