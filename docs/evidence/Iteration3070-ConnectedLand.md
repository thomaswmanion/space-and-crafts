# Iteration 3070 — Connected land and craft management

Portable Crafts now lists placed inventions in pages of six. Players can select any placement to move or remove it, with confirmation for removal. Moving retains placement order and cancellation leaves the original intact. The atlas announces arrival at a tracked region and stops directing the player along a trail. Files include `RainbowPortableCraftKit.cs`, `PortableCraftSelection.cs` and `RainbowExpanseAtlas.cs`.

The new `RainbowConnectedLandProbe.cs` samples support, slope and capsule clearance at 5 m intervals and flood-fills from the player. In isolated Rainbow Play Mode it estimated 962,725 m² connected, 134.8% of the 714,000 m² target. Bounds were x=-1150..100, z=-420..480, with four-neighbor connections and a 2.5 m height-difference limit. This is a sampled estimate. It does not prove continuous controller traversal, activity density or player experience.

Unity compiled and release WebGL built with zero errors or warnings. Physical browser input selected the first placed Pressure Jet, cancelled a move, moved it and restored the placement through Continue. [Preview](Iteration3070-ManagePreview.png) · [Result](Iteration3070-ManageResult.json). Removal, pagination and region arrival still need runtime review.
