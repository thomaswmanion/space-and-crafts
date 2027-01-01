# Iteration 3162 — Material lab browser walk

The lab now shows three colored samples, selected size, measured tint, an approach marker and shot feedback. WebGL telemetry exposes lab position, projection, selection and measurement state. The browser runner gathers materials and selects and fires using keyboard and mouse input.

Unity isolated staged acceptance passed. WebGL built with zero errors and warnings in 186.6 seconds. The corrected browser run gathered Fiber, Coil, Resin and Iron and measured all three responses at 143, 148 and 154 seconds after boot. No browser errors were reported. The first attempt used fixed screen coordinates and failed to enter Arrival. The next reached the lab but rejected a near-center projection with an overly tight tolerance. The corrected runner used normalized boot coordinates and a wider aim tolerance, with actual measurement changes required for success.

The completion image shows Splat partly hidden behind the bench and the world label has limited contrast against bright backgrounds. Physical collision and label readability need follow-up. Browser save reload, human controller feel and reference-hardware frame time remain unverified. The route time is a test result, not campaign length.

Crafting 89/100. World design 86/100 and Game Length 10/100 remain unchanged.
