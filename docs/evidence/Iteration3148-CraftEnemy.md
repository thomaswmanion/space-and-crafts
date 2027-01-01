# Iteration 3148 — Craft enemy warnings

2026-12-31. Craft enemies receive small brass fittings on their animated parts, including pencil ferrules and ink slots. Mites show a transparent warning sector and have a slower windup blend and longer recovery. Doom Orb visibility checks fall back to a complete raycast when the hit buffer fills.

## Verification

The isolated Unity probe found four fitted active crafts and a supported warning shader. Staged Mite windup, strike, recovery and settling passed. WebGL built with zero errors or warnings. Browser keyboard motion samples passed with no reported browser errors.

The timing states were staged. Natural combat contact, warning visibility against varied terrain, and physical controller feel remain unreviewed.
