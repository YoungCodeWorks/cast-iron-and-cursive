# From a phone camera to the family cookbook

Use a fresh Aspire test stack and synthetic photos. Run the browser-enabled .NET suite in [Launch and Doctor](../SKILL.md). The photos resource must reject anonymous reads.

## Contributor

1. Accept a test invitation and open **Add recipe**. Enter a title, a separate author and the ingredients and directions from a two-sided card.
2. Select both sides with **Choose photos**. Interrupt the second upload. The first preview should remain visible. Check that saving and submitting are disabled and that navigating away asks for confirmation. Retry, reload and open **My recipes**. Expect the two photos exactly once, even if the second response was lost after storage succeeded.
3. Move the front before the back. Use **Take photo** to add a dish, choose its type and add a caption. Save, reopen and submit. The camera test selects a fixture through the capture input. A physical device is needed to check the camera itself.
4. Repeat with a new recipe. Interrupt the second page and edit the first caption. Choose **Skip this photo**. If the skip response is lost, choose **Retry skip**. Confirm the organizer receives only the first page and its updated caption.

## Organizer and reader

In **Review**, compare the typed ingredients with the front, advance to the back and check the directions. Open each original and compare its bytes to the uploaded file. Approve the recipe. The reader should see ½ tsp and the dish photo. Edit the caption, change the photo to a family photo and submit the ¼ tsp revision. Check the reader still sees the old amount and caption until approval, then the new amount, type and caption.

Inspect `retry.png`, `entry.png`, `review.png`, `review-back.png`, `approved.png` and `revised.png` under each `artifacts/family/` device. Verify the narrow layout has no overflow and both source pages are legible. Check the [recipe fidelity](../../verify-recipe-fidelity/SKILL.md) steps for author credit, mixed numbers and ambiguous directions.

Submit a second card with a title and an unclear fraction. In `clarification.png`, confirm that the organizer sees the original with blank text fields. Approval should require complete text. Return it with a question and verify the contributor can reopen the card. The API test simulates a downstream timeout after reading the stored original. It checks manual recovery without calling an extraction provider.

## API and cleanup

Direct checks exercise type and dimension rejection, rotated previews, lossless originals, direct bucket denial, other families, returned submissions and replacement photos. Pause a transfer and confirm another recipe and a retry can finish. Check both URL styles with the SDK and use private path-style SeaweedFS through Aspire. After the suite, verify that its disposable PostgreSQL and SeaweedFS containers are gone. Keep synthetic evidence only.
