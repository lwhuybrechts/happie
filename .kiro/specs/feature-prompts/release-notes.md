I want you to implement a new feature: release notes. In the settings modal, the version number should become clickable. When clicked, it should show an overview of previous version numbers and some brief release notes. Decide if it can go into the same modal with a back button, or a different place is better.

Since the version numbers are generated for every Github actions run they needed to be added in hindsight, it's fine if it's a bit behind every time. Make sure to get the versions from github and see what changes they contain. Decide when to update the release notes, would it make sense to have an implementation that runs in the build pipeline, or should it be triggered whenever a PR gets merged for example? Come up with an alternative if you think that would be better.

Make sure the release notes are very consise. For most updates, just mentioning that a feature was implemented is enough. For most bugfixes it's fine to just mention some bugs were fixed. Only get specific when you think it's worth it.

Whenever there is a version that doesn't contain anything new, or the changes aren't important enough to mention, skip the version in the release notes entirely.

Try to define some rules on how to write the release notes and put that in a steering document.

Based on that, build the releasenotes for the previous versions, and let me give feedback on which versions are not worth it to mention, or about the release note details.

Discuss this feature idea with me, if you feel like it would be better to change some aspects, let me know.