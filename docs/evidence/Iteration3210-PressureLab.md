# Iteration 3210 — Pressure Routing Lab

The lab shows water moving through the selected pipe, orange reverse flow when venting, and green calibrated channels. The three outputs operate a wheel, piston and reservoir. Selecting the same valve preserves pressure; changing valves resets it. The guide now uses a screen-safe backed sign.

Unity’s isolated probe passed wrong-route venting, selection recovery, all three calibrations and the saved reward. It used the gameplay interaction and water paths with staged positions.

The final WebGL build succeeded in 192.2 seconds with zero errors or warnings. Browser keyboard and mouse input vented the wrong route, calibrated all three channels in 61 seconds after arrival, and reported no JavaScript errors. Earlier attempts exposed aim tolerance and valve-focus problems in the runner; it now re-aims and navigates to the focused valve. The preview was closed.

[Vent capture](Iteration3210-PressureVent.png) and [completion capture](Iteration3210-PressureComplete.png) show the sign and apparatus. Nearby props obscure parts of Splat and the lab in these views. Human and physical-controller review remain open.

Scores remain 578/12 = 48.17. Game Length remains 10/100.
