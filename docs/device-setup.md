# Getting SixCity onto your devices

OffsideAI does the steps marked **You**. Claude does the rest. Checked on this Mac on 24 December 2026: Unity Hub 4.0.4, Unity 6000.7.1f1, Xcode 27.0 with the iOS, tvOS and visionOS 27 SDKs. The iPhone 16 Pro Max is already paired. No signing certificate is set up yet.

## 1. Add the Unity modules (You)

1. Open **Unity Hub** and click **Installs**.
2. Find **6000.7.1f1**. Open its menu (a gear, three dots or **Manage**) and choose **Add modules**.
3. Under **Platforms**, tick **iOS Build Support**, **tvOS Build Support** and **visionOS Build Support**.
4. Start the install and wait. It is a 2.2 GB download and takes 7 GB of disk.
5. If Hub offers a newer Unity version, say no. The version is pinned.

**Claude checks:** the three platforms appear in Unity's `PlaybackEngines` folder.

## 2. Sign in to Xcode (You)

1. Open **Xcode**, then **Xcode > Settings** (Command-comma).
2. Open the accounts page (**Accounts** or **Apple Accounts**).
3. Click **+**, choose **Apple Account** and sign in with the Apple Account that belongs to your Apple Developer team.
4. Check that the team is listed. Its 10-character Team ID is at developer.apple.com/account under **Membership details**.

A paid Apple Developer membership is needed for TestFlight and the App Store. A free account can run the game on your own phone, but the app stops working after 7 days.

Never send Claude your password, a certificate or a verification code. The Team ID is not secret, so you can share that.

## 3. Prepare the iPhone (You)

1. On the iPhone, open **Settings > Privacy & Security > Developer Mode**, switch it on and restart when asked.
2. Unlock the phone and connect it by cable for the first install.
3. If it asks, tap **Trust**.

## 4. Build (Claude)

Claude runs `make build-ios`. This makes an Xcode project; nothing is signed or sent anywhere.

## 5. Sign and run (You)

1. Open the `Unity-iPhone.xcodeproj` file that Claude names.
2. In the left column, click the blue **Unity-iPhone** project, then the **Unity-iPhone** target, then **Signing & Capabilities**.
3. Tick **Automatically manage signing** and choose your **Team**. The bundle ID is `ai.offside.thesix`.
4. At the top of the window, pick your **iPhone** as the run destination.
5. Press **Run** (the triangle, or Command-R). Enter your Mac password if macOS asks to use the signing key.
6. If the phone says the developer is not trusted, open **Settings > General > VPN & Device Management**, tap your account and trust it. Then press Run again.

## 6. Test

Play for five minutes. Tell Claude about anything slow, hard to touch or wrong. Claude then adds a measured run for frame rate, memory and heat, which is the real M4 gate.

## 7. The other devices

- **iPad:** the same as the iPhone, with the same project.
- **Apple TV:** on the TV, open **Settings > Remotes and Devices > Remote App and Devices**. In Xcode 27, open **Xcode > Open Developer Tool > Device Hub**, click **+**, choose **Pair Nearby Device…** and enter the PIN. If Xcode says you may not register devices, finish the yearly device reset at developer.apple.com first. The build is ready in `sixcity-app-src/Builds/tvos`:
  1. Open `Unity-iPhone.xcodeproj` from that folder in Xcode.
  2. Select the **Unity-iPhone** project, then the **Unity-iPhone** target, then **Signing & Capabilities**. Tick **Automatically manage signing** and choose your team. Do the same for the **UnityFramework** target if Xcode asks.
  3. Choose your Apple TV at the top of the window and press the Run button.
  4. With the Siri Remote: slide forward to go, back to brake, left or right to steer. Click the centre to keep rolling and again to stop. Play/Pause to fly or land, Back for the menu.
  5. Tell Claude whether steering is too quick or slow, and whether the text is easy to read from your seat.
- **Vision Pro:** switch on Developer Mode under **Settings > Privacy & Security** and pair it in the same Xcode window. Claude then tries `make build-visionos`. Unity's free licence may refuse this build; that is an open question from M0.
