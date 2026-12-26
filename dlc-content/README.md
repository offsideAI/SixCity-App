# City downloads

Cities that players download from the landing screen. Each build writes one file per platform here:

| File | For |
| --- | --- |
| `sanfrancisco/sanfrancisco-ios-<code>.pack` | iPhone and iPad |
| `sanfrancisco/sanfrancisco-tvos-<code>.pack` | Apple TV |
| `sanfrancisco/sanfrancisco-mac-<code>.pack` | Checks on a Mac. Do not publish. |

The files are about 440 MB each and are not kept in git. They go on a GitHub Release.

## Publish

1. Open https://github.com/offsideAI/SixCity-App/releases/new
2. Under **Choose a tag**, type `city-packs` and pick **Create new tag**. The app looks for exactly this tag.
3. Title: `City downloads`.
4. Drag in the `ios` and `tvos` files. Wait until both have finished uploading.
5. Tick **Set as a pre-release** and press **Publish release**.

The repository must be public, or the app cannot fetch the files.

## Rules

- **An app and its file belong together.** The code in the file name comes from its content, and each app asks for its own code. After a new build with a new code, add the new files to the same release.
- Keep old files as long as anyone uses an app that asks for them.
- Never rename or edit a file. The app checks every part and refuses anything that was changed.

## Move to another host

Upload the same files anywhere that serves plain files over https, such as Cloudflare R2. Then put the new address in `sixcity-app-src/unity/Assets/SixCity/Resources/Packs/host.txt` and build the app again.
