# nopCommerce mobile app

The Android (and iOS) app for nopCommerce stores that run the **Cartenvo Native App** plugin. One app for every
store: it is built from the store's own settings, with the store's name, icon, colour and address, and it shows the
store's home page, categories, search and menus as native screens, drawn from what the plugin sends. Product pages,
cart and checkout open inside the app with the same customer session.

You don't need to change any code. You build the app for your store, then upload it to Google Play.

## Before you start

- A nopCommerce 4.70, 4.90 or 5.00 store with the **Native App for nopCommerce** plugin installed, reachable over
  **https**.
- On the plugin's page (admin → Configuration → Local plugins → Native App for nopCommerce → Configure), the app's
  name and the **Android package name** (for example `com.yourstore.app`) filled in. The package name can't change
  after the first upload to Google Play.
- The **App readiness check** button on that page lists what the app will show and what still needs attention.

## Build on GitHub (no installs)

1. Click **Use this template → Create a new repository** at the top of this page. Make the new repository
   **private**: the files each run makes can be downloaded by anyone in a public one.
2. In your new repository, open **Actions → Build Android app → Run workflow**.
3. Enter your store's address (for example `https://www.yourstore.com/`) and choose:
   - **preview**: an APK to install on Android phones, to try the app.
   - **release**: the bundle for Google Play (`.aab`) and an APK.
4. After about 10–15 minutes, open the finished run and download the files under **Artifacts**.

The first **release** creates your upload key and attaches it as `upload-key-SAVE-THIS` (kept 7 days). Download it,
keep it somewhere safe, and add its three values as repository secrets (Settings → Secrets and variables → Actions)
as its README.txt explains, so every later build is signed with the same key. Google Play only accepts updates
signed with it.

| Secret | What |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | The upload key file, base64-encoded |
| `ANDROID_KEY_ALIAS` | Its alias (default `upload`) |
| `ANDROID_KEY_PASS` | Its password |
| `FIREBASE_JSON` | Optional, for push notifications: your Firebase Android app's `projectId`, `applicationId`, `apiKey` and `senderId` as JSON |

Each run's number is the app's build number, so every new release can be uploaded to Google Play. Private
repositories on GitHub's Free plan include 2,000 build minutes a month, enough for over a hundred builds.

## Build on your computer

Install [.NET 10](https://dotnet.microsoft.com/download), [PowerShell 7](https://aka.ms/powershell), JDK 17 and
the .NET MAUI Android workload, then let .NET fetch the Android SDK:

```powershell
dotnet workload install maui-android
cd app/Cartenvo.NativeApp.Mobile
dotnet build -t:InstallAndroidDependencies -f net10.0-android "-p:AndroidSdkDirectory=$HOME/android-sdk" -p:AcceptAndroidSDKLicenses=true
cd ../..
```

Then build (set `ANDROID_HOME` to the SDK folder):

```powershell
./app/Build-Brand.ps1 -Brand ./app/brands/mystore -From https://www.yourstore.com/ -Configuration Release -Apk
```

That downloads the store's settings and icon into `app/brands/mystore` and builds an APK and a bundle signed with
the debug key, for testing. For Google Play, add your upload key:

```powershell
$env:CARTENVO_KEY_PASS = '<the key password>'
./app/Build-Brand.ps1 -Brand ./app/brands/mystore -Configuration Release -Apk -KeyStore ./upload.keystore -KeyAlias upload -BuildNumber 2
```

Create an upload key once with `keytool -genkeypair -keystore upload.keystore -alias upload -keyalg RSA -keysize 4096 -validity 10000`.

## Publishing on Google Play

1. Create the app in [Google Play Console](https://play.google.com/console) (a one-time $25 developer account).
2. Upload the `.aab` under Test and release. Use Play App Signing (the default): Google keeps the app's signing key,
   and your upload key only proves the uploads are yours.
3. The build writes `review-notes.md` next to the app: the answers for Play's Data safety form and the store
   review, ready to fill in.

## iOS

The app runs on iOS too, but building it needs a Mac with Xcode and an Apple Developer account ($99 a year). It isn't
part of the GitHub workflow yet.

## License

[PolyForm Shield 1.0.0](LICENSE): you may use, change and share this app, including to build and publish your
store's app, but not to make a product that competes with Cartenvo.
