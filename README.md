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
- The **Readiness check** tab on that page lists what the app will show and what still needs attention.

## Build on GitHub (no installs)

Your app is built on **your own GitHub account**. The quickest way: on the plugin's **App builds** page click
**Connect to GitHub**, approve the Cartenvo App Builder app, and the page creates your private build repository,
starts builds, saves your upload key and hands you the files ([the quick way](docs/SETUP.md#the-quick-way-connect-to-github)).

By hand, with your own copy of this repository (**[the setup guide](docs/SETUP.md)** walks through every click):

1. Click **Use this template → Create a new repository** at the top of this page, and make it **private**: the
   files each build makes can be downloaded by anyone in a public one.
2. Create a [read-only fine-grained token](docs/SETUP.md#4-create-a-read-only-access-token) for your copy and save
   it on the plugin's **App builds** page, which then checks the whole set-up and lists your builds.
3. In your copy open **Actions → Build Android app → Run workflow**, enter your store's address and choose
   **preview** (an APK to try on Android phones) or **release** (the `.aab` for Google Play, and an APK).
4. After 10–15 minutes download the files under **Artifacts** on the finished run.

The first **release** creates your upload key and attaches it as `upload-key-SAVE-THIS` (kept 7 days): save it as
the repository's secrets, so every later build is signed with the same key. Google Play only accepts updates
signed with it.

| Secret | What |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | The upload key file, base64-encoded (`ANDROID_KEYSTORE_BASE64.txt` in the key's folder) |
| `ANDROID_KEY_ALIAS` | Its alias (default `upload`) |
| `ANDROID_KEY_PASS` | Its password |
| `FIREBASE_JSON` | Optional, for push notifications: the `google-services.json` of your Firebase Android app |

Builds use Cartenvo's latest app, so your copy doesn't go stale; set the repository variable `APP_SOURCE` to `this`
to build your copy's own code instead, or `APP_REF` to a release tag to stay on it. Each run's number is the app's
build number. Private repositories on GitHub's Free plan include 2,000 build minutes a month, enough for over a
hundred builds.

**Need help?** We'll set it up with you: [ask for set-up help](https://github.com/Cartenvo-BD/nopcommerce-mobile-app/issues/new?title=Help%20setting%20up%20app%20builds).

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
