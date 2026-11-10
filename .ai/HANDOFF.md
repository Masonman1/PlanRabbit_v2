- CalibrateLine locks the calibrate end with Ortho and ShowCalibrateLine paints that segment, both in ScalePresets.cs. review.
- GeometryLength.Walk still stops at the last stored point, so the closing side of a four-corner box is painted and is not a hit, insert, or snap edge. review.
- TryLiveDragRect and GuideBoxMatches still require five box points. review.
- ReadSection drops the fifth corner of a stored box, and DeleteSection still matches that stored point. review.

## Packet

- AGENTS.md states that a packet does not preserve old rows.
- Files: AGENTS.md, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
