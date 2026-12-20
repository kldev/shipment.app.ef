---
paths:
  - "apps/Shipment.Web/**"
---

# Host and pages (ADR 0002, 0005, 0009, 0010)

- Pages inject the slices' handlers (`@inject CreatePartner.Handler`) and make no HTTP calls to their own host. Show
  `error.Message` of a refusal as it is.
- A page calls a save, and a read that may fail alone, through `Attempt`: it logs an exception and gives the message to
  show. Any other failed read is caught by the error boundary in `MainLayout`.
- The page makes the id of a new aggregate once, with `Guid.CreateVersion7()`, so a retried save is the same save.
- A detail page is composed of cards; each card calls its own context's slice and fails alone.
- `Program.cs` only lists areas, one line each, in the blocks `builder { }` and `app { }`. The code is in `Startup/`, as
  C# extension blocks.
- A loop over rows of data has `@key` with the row's id.
- Styles: edit `Styles/app.css`, never `wwwroot/css/app.css`. The output is built and committed; run `npm install` once
  in `apps/Shipment.Web`, otherwise the build skips Tailwind.
- Icons: add the Lucide name to `apps/Shipment.Web/tools/generate-icons.py` and run that script with Python 3 (needs
  `npm install`). Never edit `LucideIcons.g.cs`.
- A new or changed screen is checked in the browser, with a screenshot in `docs/screens/`.
