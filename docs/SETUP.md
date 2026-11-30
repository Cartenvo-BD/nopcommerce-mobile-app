# Set up your app builds

This guide takes you from a store with the **Native App for nopCommerce** plugin to your app on an Android phone
and on Google Play. Your app is built on **your own GitHub account**, in a private copy of this repository: you
need no software on your computer, and GitHub's free plan covers about a hundred builds a month.

It takes about 20 minutes, plus 15 minutes for each build. Nothing here needs programming.

> **Would you rather not do it yourself?** We'll set it up with you, or for you:
> [ask for set-up help](https://github.com/Cartenvo-BD/nopcommerce-mobile-app/issues/new?title=Help%20setting%20up%20app%20builds).

The plugin's **App builds** page (admin → Configuration → Local plugins → Native App for nopCommerce → Configure →
App builds) checks every step below and says what is missing. Keep it open in another tab while you go.

## The quick way: Connect to GitHub

After [Before you start](#before-you-start) and [step 1](#1-fill-in-the-app-details), open the **App builds** tab:

1. Click **Connect to GitHub**. The page shows a code (already copied for you). Click **Open GitHub**, paste the
   code, and click **Authorize Cartenvo App Builder**. No GitHub account yet? Create one first, free.
2. Click **Install Cartenvo App Builder**, choose your account and **All repositories** (or only the build
   repository, once it exists), and click **Install**. Back on the App builds page, click **I've installed it**.
3. Click **Create the repository**. The page makes a private repository on your account with the build steps in it.
4. Click **Build preview**. In about 15 minutes the build shows under **Recent builds**: download it, unzip it and
   install the `.apk` on an Android phone.
5. Click **Build release** for Google Play. When it finishes, the page offers **Save the upload key**: click it.
   The key becomes your repository's secrets, the store keeps an encrypted backup (**Download the key backup**:
   keep that file somewhere safe), and every later release is signed with it.
6. For push notifications, paste your Firebase Android app's `google-services.json` in the page's **Push
   notifications in the app** box ([where to find it](#push-notifications)).
7. Upload the `.aab` to Google Play: [step 8](#8-publish-on-google-play).

The app only reaches the repositories you installed it on, and the store keeps its connection encrypted.
**Disconnect** on the page removes it from the store; to remove it on GitHub too, open your picture → Settings →
Applications → Authorized GitHub Apps → Cartenvo App Builder → Revoke.

The steps below do the same by hand, with your own copy and a read-only token, if you'd rather not install the app.

- [Before you start](#before-you-start)
- [1. Fill in the app details](#1-fill-in-the-app-details)
- [2. Create a GitHub account](#2-create-a-github-account)
- [3. Make your own copy of the app](#3-make-your-own-copy-of-the-app)
- [4. Create a read-only access token](#4-create-a-read-only-access-token)
- [5. Turn on Actions](#5-turn-on-actions)
- [6. Run your first build](#6-run-your-first-build)
- [7. Save the upload key](#7-save-the-upload-key)
- [8. Publish on Google Play](#8-publish-on-google-play)
- [Push notifications](#push-notifications)
- [Keeping your copy up to date](#keeping-your-copy-up-to-date)
- [When a build fails](#when-a-build-fails)
- [Questions](#questions)

## Before you start

- A nopCommerce 4.70, 4.90 or 5.00 store with the **Native App for nopCommerce** plugin installed.
- The store answers at its **public https address** (for example `https://www.yourstore.com/`), and that is the
  store's URL in admin → Configuration → Stores. GitHub's computers download your app's settings from there, so a
  store that only runs on your own computer or office network can't be built this way.
- For Google Play: a [Google Play developer account](https://play.google.com/console/signup) (a one-time $25).
  You only need it at step 8.

## 1. Fill in the app details

In your store's admin, open **Configuration → Local plugins → Native App for nopCommerce → Configure**. On the
**Settings** tab:

1. **The app**: the app's name (at most 30 characters, shown under the icon), its colour, and its icon: a square
   PNG of 1024 × 1024 pixels, without transparency, with the logo inside the middle two thirds.
2. **Store links open the app → Android package name**: your app's unique name on Google Play, written backwards
   like a web address, for example `com.yourstore.app`. Lower case letters, digits and dots only.
   **It can't be changed after the first upload to Google Play**, so choose it with care.
3. Click **Save**.

Then open the **Readiness check** tab: it shows how your home page, menus and plugins come out in the app.

## 2. Create a GitHub account

Go to [github.com/signup](https://github.com/signup) and create a free account (a personal one is fine; your
company's GitHub organization works too). Confirm your email address when GitHub asks.

## 3. Make your own copy of the app

1. Signed in to GitHub, open [github.com/Cartenvo-BD/nopcommerce-mobile-app](https://github.com/Cartenvo-BD/nopcommerce-mobile-app).
2. Click the green **Use this template** button at the top, then **Create a new repository**.
3. **Owner**: your account (or your organization). **Repository name**: anything, for example `yourstore-app`.
4. Choose **Private**. This matters: the app files of each build can be downloaded by anyone in a public
   repository, and a release build only creates your upload key in a private one.
5. Click **Create repository**.

Your copy is ready in a few seconds. Its address is `github.com/<owner>/<name>`, and **owner/name** (for example
`yourname/yourstore-app`) is what the App builds page asks for.

## 4. Create a read-only access token

The App builds page reads your private repository with a token: a password for programs, limited to what you
allow. This one can only **read**: it can't start builds, change files or see your secrets' values.

1. On GitHub, click your picture (top right) → **Settings** → **Developer settings** (at the bottom of the left
   menu) → **Personal access tokens** → **Fine-grained tokens** → **Generate new token**.
   Or go straight to [github.com/settings/personal-access-tokens/new](https://github.com/settings/personal-access-tokens/new).
2. **Token name**: `nopCommerce app builds`.
3. **Resource owner**: the account or organization that owns your copy.
4. **Expiration**: up to a year. The App builds page warns you two weeks before it ends.
5. **Repository access**: **Only select repositories**, and pick your copy (`yourstore-app`).
6. **Permissions → Repository permissions** (click **Add permissions** on newer GitHub pages), set each to
   **Read-only**:

   | Permission | Why |
   |---|---|
   | **Actions** | to see the build workflow and its builds |
   | **Contents** | to check your workflow file is the latest |
   | **Secrets** | to check the upload key is saved (only the names; GitHub never shows the values) |
   | **Metadata** | added by GitHub automatically |

7. Click **Generate token** and copy it right away (it starts with `github_pat_`). GitHub shows it only once.
8. In your store's admin, open the **App builds** tab. Enter the **Repository** (owner/name), paste the **Access
   token**, and click **Save and check**.

The page now checks your copy. Green ticks mean ready; anything else says what to do, with a link back here.

If your copy belongs to an organization, its owners may have to approve the token first (Organization settings →
Personal access tokens → Pending requests).

## 5. Turn on Actions

Actions are GitHub's build computers. In a new copy they are usually on already. If the App builds page says the
workflow is turned off:

1. Open your copy on GitHub and click the **Actions** tab.
2. If GitHub asks, click **I understand my workflows, go ahead and enable them**.
3. Click **Build Android app** on the left. If it shows **Enable workflow**, click it.

## 6. Run your first build

Start with a **preview**: an app to install on an Android phone and try, before anything goes to Google Play.

1. On the App builds page click **Run a build on GitHub** (or, in your copy, **Actions → Build Android app**).
2. Click **Run workflow** on the right. Fill in:
   - **The store's address**: exactly as the App builds page shows it, for example `https://www.yourstore.com/`.
   - **kind**: `preview`.
   - **Version shown to customers**: `1.0` for now.
   - **Build number**: leave it empty.
3. Click the green **Run workflow** button. The build appears in the list; it takes 10 to 15 minutes.
4. When it shows a green tick, click it. Under **Artifacts** at the bottom, download the file named after your
   package (a .zip). It holds the `.apk`, the app.
5. Send the `.apk` to an Android phone (email, Google Drive, a USB cable) and open it there. Android asks to allow
   installing apps from that source the first time: allow it, and install.

The App builds page lists each build, with its files for 14 days.

## 7. Save the upload key

Google Play only accepts updates of your app that are signed with the same **upload key**, so the first
**release** build makes one, and you keep it.

1. Run a build as in step 6, with **kind** `release`.
2. When it finishes, download both files under **Artifacts**: your app's files, and **upload-key-SAVE-THIS**.
   The key is deleted from GitHub after 7 days: download it now, unzip it and keep the folder somewhere safe
   (a password manager or a backed-up drive). Anyone with it can sign apps as you.
3. In your copy on GitHub open **Settings → Secrets and variables → Actions** and click **New repository secret**
   three times:

   | Name | Secret |
   |---|---|
   | `ANDROID_KEYSTORE_BASE64` | the whole text of `ANDROID_KEYSTORE_BASE64.txt` from the key folder |
   | `ANDROID_KEY_ALIAS` | `upload` |
   | `ANDROID_KEY_PASS` | the password in the key folder's `README.txt` |

From now on every release build is signed with this key. The App builds page shows **Upload key: saved as
secrets**. Already have an upload key from an earlier app? Use it instead: base64-encode the file (Windows
PowerShell: `[Convert]::ToBase64String([IO.File]::ReadAllBytes("upload.keystore")) | Set-Clipboard`; Mac:
`base64 -i upload.keystore | pbcopy`) and save the three secrets before the first release build.

## 8. Publish on Google Play

1. In [Google Play Console](https://play.google.com/console) click **Create app**: its name, language, App, Free,
   and accept the declarations.
2. **Test and release → Testing → Internal testing → Create new release**. Keep **Play App Signing** on (the
   default): Google keeps the key that signs the app on phones, and your upload key only proves the uploads come
   from you.
3. Upload the `.aab` file from the release build, and roll it out to your internal testers.
4. Fill in the store listing, content rating, target audience and **Data safety**. The build's `review-notes.md`
   has the answers the app needs; the account deletion page is listed on the plugin's Settings tab.
5. **Setup → App signing**: copy the **SHA-256 certificate fingerprint** of the app signing key (and the upload
   key) into the Settings tab's **Android signing certificates**, and save. Then links to your store open the
   app on phones that have it.
6. When the testers are happy, promote the release to production.

Each later update: run a release build with a higher **Version shown to customers** (for example `1.1`) and upload
its `.aab`. The build number grows by itself.

## Push notifications

The app can receive order updates and your messages through Firebase Cloud Messaging.

1. In the [Firebase console](https://console.firebase.google.com/) create a project (or use the one you have).
2. **Project settings → General → Your apps → Add app → Android**, with your Android package name. Download the
   `google-services.json` it offers.
3. In your copy on GitHub add a repository secret **`FIREBASE_JSON`** with the whole text of that file. Builds from
   now on include it.
4. In the same Firebase project open **Project settings → Service accounts → Generate new private key**, and paste
   the downloaded file on the plugin's Settings tab under **Push notifications**. Then the store can send.

## Keeping your copy up to date

Builds use Cartenvo's latest app by default, so app improvements reach your next build without anything to do.
Only the workflow file in your copy (`.github/workflows/build-android.yml`, the build steps) stays as it was. When
the App builds page says it differs from Cartenvo's latest:

1. Open [the latest workflow file](https://github.com/Cartenvo-BD/nopcommerce-mobile-app/blob/main/.github/workflows/build-android.yml)
   and click **Copy raw file** (the copy icon above the text).
2. In your copy open the same file, `.github/workflows/build-android.yml`, and click the pencil (**Edit this file**).
3. Select all its text, paste, and click **Commit changes**.

Changed the app's code in your copy and want builds to use it? Add a repository **variable** (Settings → Secrets
and variables → Actions → Variables) named `APP_SOURCE` with the value `this`. To stay on one release of
Cartenvo's app, add `APP_REF` with that release's tag.

## When a build fails

Open the failed build on GitHub: its summary says what happened, and the step with a red cross has the details.
The usual reasons:

| What it says | What to do |
|---|---|
| The store can't be reached, or a 404 for `/app/v1/manifest` | Check the store's address (https, as the App builds page shows it), that the plugin is installed, and that the website answers from outside your network. |
| No Android app ID / package name | Fill in the Android package name on the Settings tab and save. |
| The icon must be PNG or SVG | Upload the icon again as a PNG. |
| `ANDROID_KEYSTORE_BASE64 is set but ANDROID_KEY_PASS is not` | Add the missing secret (step 7). |
| A new upload key is only created in a private repository | Make your copy private, or add your own key as secrets. |
| firebase.json has no Android app with the package name | Add an Android app with your package name in Firebase and use its google-services.json. |

Run the build again after fixing it. Still stuck? [Ask us](https://github.com/Cartenvo-BD/nopcommerce-mobile-app/issues/new?title=Help%20setting%20up%20app%20builds):
include the build's link (it is private, so we can't open it, but the link tells us which step).

## Questions

**Does Cartenvo see my store or my builds?** No. Builds run on your GitHub account, in your private copy. The
plugin's App builds page talks to GitHub directly from your store with your read-only token.

**What does it cost?** GitHub's free plan includes 2,000 build minutes a month for private repositories; a build
takes about 15. Google Play charges $25 once.

**And iOS?** The app runs on iOS too, but building it needs a Mac with Xcode and an Apple Developer account ($99 a
year). It isn't part of these builds yet; ask us if you need it.
