# Harness decisions and change requests

Smaller decisions `D-Hnn` and change requests `CR-Hnn` of the harness. Architecture decisions are HADRs in [adr/](adr/).

## Decisions

| Id | Date | Decision | Owner's words |
|---|---|---|---|
| D-H01 | 2026-12-23 | The harness has its own design documents in `docs/harness/`, written from the general to the detail with a gate at each layer | "nên đi từ khái quát yêu cầu đến chi tiết từng phần" |
| D-H02 | 2026-12-23 | Harness architecture decisions are kept apart in `docs/harness/adr/` and refer to the project's ADRs when needed | "tôi muốn adr để riêng cho phần harness, và có tham chiếu tới adr khác khi cần" |
| D-H03 | 2026-12-23 | Older harness documents are discussed and rewritten here; they are not followed as they are | "các tài liệu cũ sau khi ta thảo luận sẽ ghi lại trong phần harness (có chỉnh sửa nếu cần)" |
| D-H04 | 2026-12-23 | One model, two ways in: connectors and wires exist once in the project; the schematic and the harness view both edit them, and a harness may be made directly with no schematic page. No synchronising, no separate harness schematic | "Cách C" |
| D-H05 | 2026-12-23 | v1 prints on A3; a segment's length is a number, the drawing is not to scale | "In 1:1 tạm thời không cần, giữ mức in ở khổ A3, chiều dài dây thể hiện trên số" |
| D-H06 | 2026-12-23 | The 1:1 formboard is an add-on; the core keeps and exposes what it needs through the Sdk | "Phần in bản gá tôi dự định viết thành 1 addon" |
| D-H07 | 2026-12-23 | ~~Multi-core cables and twisted / shielded pairs are not in v1~~ (changed by D-H24) | "Cáp nhiều lõi và dây xoắn đôi tạm thời không cần đưa vào" |
| D-H08 | 2026-12-23 | A harness is assigned per connector (each mating end belongs to one harness); a wire's harness follows from its two ends. A mounting location only proposes a harness; one location may hold several harnesses | "Gán bó theo giắc, vị trí lắp chỉ là gợi ý ... OK" |
| D-H09 | 2026-12-23 | A wire passing an inline connector keeps its number on both sides; the two pieces are told apart by their harness (W1-1023, W2-1023) | "Theo bạn đề xuất" |
| D-H10 | 2026-12-23 | v1 also has: ring terminals on studs; splices with their place on the topology and a splice list; devices with flying leads; two wires in one cavity, spare wires and cavities; production data of a wire (type, colour, size, strip length, end allowance, service loop); wire markers and harness labels; the view side on connector charts; an overview of the harnesses and how they mate; part number and revision of each harness | "Ok" (to items 3-11) |
| D-H11 | 2026-12-23 | The wiring inside a cabinet has no topology and no branches: its wires have a length each, which may be left empty, and it gets a cut list. The company uses fuse / relay boxes bought ready, cabinets wired by hand, small junction boxes, and mixes of them (a cabinet whose wires come in through cable glands) | "Tủ điện thì bên trong không cần sơ đồ hay nhánh, chỉ cần chiều dài dây và bảng cắt dây (tuy nhiên cũng không yêu cầu bắt buộc nhập chiều dài dây)"; "dùng cả 3 loại, có khi còn có dạng lai" |
| D-H12 | 2026-12-23 | Each pin of a connector is a function of its own: drawn alone, or with neighbouring pins as one group symbol, on any page; the connector knows all its pins; cross-references say where the others are; a pin drawn nowhere is a spare cavity, not an error | "Chân giắc rải rác -> Như bạn đề xuất" |
| D-H13 | 2026-12-23 | A bridge built into a connector or device is an internal link of its part; a bridge the shop makes is a real wire (two wires in one cavity) | "Đúng" |
| D-H14 | 2026-12-23 | A relay and its own socket (one to one) are one device with several pins; the socket is a second part of the device | "Đế cắm và thiết bị là quan hệ 1-1 ... ta xem chúng như 1 thiết bị nhiều chân" |
| D-H15 | 2026-12-23 | A housing's cavity numbers are the device's pin numbers by default and can be changed | "mặc định giống chân, cho sửa" |
| D-H16 | 2026-12-23 | A stud or ground point takes a limited number of ring terminals | "giới hạn số cos" |
| D-H17 | 2026-12-23 | A wire may end nowhere (a spare wire folded back and taped) | "đúng" |
| D-H18 | 2026-12-23 | A wire's colour, size and type are one value, edited from the schematic or the harness alike; numbers come from the project's numbering | "Đúng như bạn nói" |
| D-H19 | 2026-12-23 | A bulkhead connector has a housing on each side (both are plugs at this company), each with its own connector chart and view side | "Như bạn đề xuất"; "hai phía đều là giắc cắm" |
| D-H20 | 2026-12-23 | The list of what changed in one harness since its release comes after v1 | "Có thể làm sau không?" |
| D-H21 | 2026-12-23 | A second wire drawn to a pin that has one asks: Splice (the wires meet in a splice on the harness) / Two wires in this cavity (a bridge) / Cancel; the answer can be made the default in Settings | "Như bạn đề xuất" |
| D-H22 | 2026-12-23 | Two pins on different pages are wired by an off-page wire on the schematic, or by *Bridge* on cavities chosen in the connector table (wires 1-3, 3-4 made at once) | "Như bạn đề xuất" |
| D-H23 | 2026-12-23 | A holder that takes many devices (a fuse box) has slots. A fuse is a device of its own, drawn in its circuit and *plugged into* a slot (one at a time, a run at once, or asked when placed); its symbol shows the slot and the real pin; a wire drawn to the fuse ends, on the harness, where the slot really is (a terminal of the slot, or a pin of the box's connector through the box's internal links). One place in the design decides that end. The box has an overview of its slots | "Giá cầu chì -> như bạn đề xuất" |
| D-H24 | 2026-12-23 | Multi-core cables are in v1 (changes D-H07): a cable has a tag and a cable part (cores with their colours or numbers, outer diameter, shield); each core is a wire of the project; wires become cores by a cable mark on the schematic or by *Put in cable*; a cable runs alone or inside a harness; cable glands are chosen from its outer diameter; cable and core tables, cable cut list. A shielded twisted pair (CAN) is a cable of two cores and a shield | "Đưa cáp nhiều lõi vào v1 -> Ok" |
