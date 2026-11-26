# Trim task titles

Kind: bug

## Summary

Titles are stored exactly as the client sent them. A title of `"  Buy milk  "` is accepted and returned with the spaces. Lists and later edits show the padding, and `"Buy milk"` and `"  Buy milk  "` are different tasks.

## Steps to reproduce

1. `POST /tasks` with `{ "title": "  Buy milk  " }`.
2. Read the response, or `GET /tasks/{id}`.

## Expected

The stored and returned title is `"Buy milk"`. Leading and trailing whitespace is removed. A title that is empty after trimming is rejected with the same `400` as a blank title.

## Actual

The title is stored as `"  Buy milk  "`. The integration test `Create_preserves_surrounding_whitespace_in_titles` locks this in. All-whitespace titles are already rejected by `TaskValidation`.

## Acceptance criteria

- [ ] `POST` and `PATCH` trim `title` before saving.
- [ ] `"   "` and `""` still return `400` with `"Title is required."`
- [ ] The length limit of 120 applies to the trimmed title.
- [ ] `Create_preserves_surrounding_whitespace_in_titles` is updated to expect the trimmed title. Add a PATCH case. Do not delete the test.
- [ ] Unit tests in `TaskValidationTests` cover a padded title if trimming lives in `TaskValidation`.
- [ ] Notes are not trimmed. Only titles.

## Out of scope

- Case-insensitive duplicate detection.
- Unicode normalization beyond `string.Trim` (no compatibility decomposition, no collapsing of internal spaces).
- Changing the maximum length.

## Contract impact

No pact change. The published interactions use `"Buy milk"` with no padding, and the JSON shape is unchanged. Re-run `dotnet test` so provider verification still passes. Do not edit the pact file by hand.

## Notes

`TaskValidation.ValidateTitle` uses `string.IsNullOrWhiteSpace` and then checks `title.Length` on the raw string. Decide whether trim happens inside `TaskValidation` (so every caller shares it) or in `TaskEndpoints` before validation. Validation of the trimmed value is the behaviour above. Keep the error text `"Title is required."` so existing assertions stay true.
