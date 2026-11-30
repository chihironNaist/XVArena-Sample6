# Cross stomp Play checks

Result: PASS
Unity: 6000.3.11f1
Scene: Assets/XVArena/Scenes/StarHarvest.unity

Real Update/public APIs; P2 score is seeded for damage testing. Physical keyboard, projection and hardware are not tested.

PASS movement via real Update and crystal collection.
PASS immediate wobble, four-arm collapse, retained center; delay 1.002576 seconds.
PASS red collapse visual and persistent center renderer.
PASS moving into hazard halves score, rounded down, with damage protection.
PASS five-second restoration and no repeated standing penalty.
PASS second charge used; third request rejected.
PASS first charge recovers after ten real seconds.
PASS second charge recovers after twenty seconds; capacity two.
PASS reset: positions, scores, all tiles, charges and immunity.

![01_movement_score.png](01_movement_score.png)

![04_cross_warning.png](04_cross_warning.png)

![02_break.png](02_break.png)

![05_half_penalty.png](05_half_penalty.png)

![06_recharge.png](06_recharge.png)

![03_reset.png](03_reset.png)
