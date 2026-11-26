# ParkPhoto — Parking Photo Validation for Micromobility Rentals

An ASP.NET Core API and mobile-friendly web flow that decides whether a rented e-scooter or bike was parked correctly **before the rental can end**. The rider photographs the parked vehicle; the API checks that the photo is genuine and fresh, then analyses the scene and approves it, rejects it with a reason, or sends it to a human reviewer.

**Stack:** C# · ASP.NET Core 9 Web API · Entity Framework Core (SQLite) · SixLabors.ImageSharp · OpenAI vision API (optional) · xUnit

## How ending a rental works

```
Start end-session ──▶ Upload photo + GPS ──▶ Capture checks ──▶ Image quality ──▶ Scene analysis
                                              (camera, not gallery;  (size, blur,     (OpenAI vision, or a
                                               fresh timestamp;       exposure)        rule-based local
                                               GPS accuracy)                           analyser as fallback)
                                                                                            │
                         ┌──────────────────────────────┬───────────────────────────────────┤
                    Approved                        Rejected                          Unclear / low confidence
                 rental completes          rider sees the reason             retry; after N attempts the rider
                                           (blocking sidewalk, crosswalk,    can submit the photo for manual
                                           building entrance, road…)         review (/review.html)
```

Design choices worth noting:
- **Never approves when unsure.** A positive result below the confidence threshold is downgraded to "unclear".
- **Anti-cheating checks** on the upload: gallery photos, stale timestamps and inaccurate GPS are rejected before any analysis runs.
- **Pluggable analysers** behind `IParkingSceneAnalyzer`: the OpenAI analyser is used when an API key is configured, otherwise a local rule-based analyser — the app runs fully offline.
- **Human-in-the-loop review** after repeated unclear results, with a reviewer page to accept or reject.

## API

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/rentals/active` | The rider's active rental |
| POST | `/api/rentals/{id}/end/session` | Start a time-limited end-of-rental photo session |
| POST | `/api/rentals/{id}/end/inspect` | Upload the photo (multipart) and get a decision |
| POST | `/api/rentals/{id}/end/review` | Send the rental to manual review |
| GET | `/api/reviews` | Pending reviews |
| POST | `/api/reviews/{id}/resolve` | Accept or reject a reviewed parking |

## Run locally

Requires the .NET 9 SDK.

```bash
dotnet run --project src/RentalParking.Api
```

Open the app at the URL printed in the console (rider flow at `/`, reviewer page at `/review.html`). The database is created and seeded with a demo rental on first run.

To use the OpenAI analyser, set an API key (never commit it):

```bash
export OPENAI_API_KEY=sk-...          # Windows PowerShell: $env:OPENAI_API_KEY="sk-..."
```

Thresholds (confidence, photo age, session length, minimum resolution, GPS accuracy, attempts before review) live in `appsettings.json` under `ParkingAnalysis`.

## Tests

```bash
dotnet test
```

23 xUnit tests cover the capture policy, the end-rental workflow, the local scene analyser and parsing of the vision model's response. They run on every push via GitHub Actions.

## Project structure

```
src/RentalParking.Api/
  Controllers/        Rentals, Reviews
  Services/           EndRentalService, CapturePolicy, photo storage
  Services/Analysis/  Image quality, OpenAI + local scene analysers, response parser, pipeline
  Domain/             Rental, Vehicle, ParkingInspection, ParkingReview…
  wwwroot/            Rider and reviewer web pages
tests/RentalParking.Tests/
```

## Author

**Ayça Boşnak** · [GitHub](https://github.com/aycabosnak) · [LinkedIn](https://www.linkedin.com/in/ay%C3%A7a-bo%C5%9Fnak-484124294)
