# Protect the family cookbook

Families trust us with handwritten recipes and photographs. Keep it easy for a relative to contribute while protecting the collection from strangers, automated abuse and a breach that could expose many families at once.

## Keep each cookbook private

Descope verifies identity. The API checks current membership, role and access to the requested recipe revision. Apply those checks to every resource, including search results, original photos, previews and future exports.

For example, Sam organizes The Orchard Table and contributes to The Garden Table. While using The Garden Table, Sam cannot review a cousin’s Garden submission or open an Orchard photo through a saved link.

## Let relatives join by invitation

An invitation lets a relative send a recipe from a phone without setting up email sign-in. We accept that the first person to redeem the link can join as that contributor, even if someone forwarded it to the wrong person. Links work once and expire after seven days.

If someone forwards a pending link, revoke it. If someone may have accepted it, remove access and verify the intended relative privately before [inviting them back](access.md#remove-or-restore-a-contributor). Removing access ends sessions for that cookbook on the next request. Copies already downloaded stay with the recipient.

If a guest loses a phone, verify them privately and [replace the link on their existing profile](access.md#recover-device-access). This ends access on the lost phone and keeps their drafts without requiring email sign-in.

## Give organizers responsibility for what gets published

The API checks [file types and sizes](photos.md#file-limits-and-privacy). A valid image can still be inappropriate. Organizers review submissions before publication and can return them for changes.

Families still need a [private way to report serious abuse](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/42). Contributors also need a way to [request removal of their work](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/30). Removing a contributor leaves recipes and photos in the cookbook. A photo omitted from a new revision can still exist in earlier ones.

## Keep processing under our control

We use infrastructure providers for hosting, databases and private storage. Never send family uploads or their contents to external processing services, including free AI, transcription or moderation APIs.

The API creates photo previews itself. For future transcription, process cards on the device or in software we host. If that cannot work privately, keep photo submission and manual entry available.

## Limit how much a breach could expose

The API can read originals and recipe text today. Restrict operator access to the work that requires it. Keep databases, photo storage and backups private. Keep family content, invitation links and credentials out of logs and public issues. Use synthetic examples for testing. After a restore, [reconcile access](access.md#before-reopening-a-restored-database) so an old backup cannot reinstate a removed member.

Our long-term goal is for even site operators to be technically unable to read family content. Account for that goal when designing search, printing, transcription and recovery.

## Match safeguards to the risk

Name the threat, who could be harmed and how the change helps. For example, if bots repeatedly hit invitation endpoints, evaluate request limits before asking every relative to verify an email address. Check the result in the [beta security review](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34) and keep sensitive evidence private.
