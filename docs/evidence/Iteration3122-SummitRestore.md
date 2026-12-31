# Iteration 3122 — Summit survey restoration

2026-12-31. The nearby Summit Wind Survey objective now shows the horizontal distance to the next vane and explicitly prompts interaction after using a Lift or Span.

The isolated survey probe now reconstructs the completed survey from the saved claim, checks all three measurements and rejects a duplicate reading.

## Verification

Unity recompiled. The isolated survey probe passed physical Span/Lift/Span use, partial disk reconstruction, and completed claim reconstruction. The staged placements do not establish a natural post-reload route. The Summit Coach probe passed selector and staged live-text checks. WebGL built with zero errors or warnings, and browser journal smoke reported no errors.

The new distance text has not been visually reviewed during natural play or on a physical controller. Scores remain unchanged pending that review.
