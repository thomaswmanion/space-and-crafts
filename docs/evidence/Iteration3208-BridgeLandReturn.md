# Iteration 3208 — Bridge land return

After crafting, the Ribbon Bridge deploys a collidable earthen shoulder connected to the banks, with woven chevrons. The shoulder is sampled against the landscape and rejects unsafe grades.

The first Unity probe found no return on the right side. Landscape raycasts showed steep base terrain there. Sampling the left side and checking the finished shoulder’s grade produced a valid route. A second probe reached the mesh boundary; the test endpoint moved one sample inward to avoid an edge raycast ambiguity.

The final isolated Unity probe checked 13 continuous support samples and drove Splat to the bank with 27/28 grounded frames. It staged Splat on the shoulder and did not test a real missed jump or visual legibility. WebGL built in 213.4 seconds with zero errors or warnings. The continuous browser story route passed the rescue and hub unlock in 215 seconds with no JavaScript errors. That route did not visit the optional shoulder. The preview was closed.

World design is 88/100. Overall is 578/12 = 48.17. Game Length remains 10/100.
