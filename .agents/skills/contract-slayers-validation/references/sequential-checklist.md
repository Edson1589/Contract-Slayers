# V0.2 checklist and phase acceptance

Sources: [development checklist v0.2](../../../../Docs/Design/Contract_Slayers_Checklist_Desarrollo_v0.2.docx) and [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026. This map does not replace the 72 tasks' original Previas and Verificación fields and does not record current completion.

## GDD phases and checklist work packages

The GDD has phases 0-5. The checklist splits these into 12 work packages, each containing six tasks. Use the letter as well as the phase number when identifying requested work.

| GDD phase | Checklist package | Tasks | Scope and exit evidence |
| --- | --- | --- | --- |
| 0 Audit | 0A Auditoría del proyecto | T001-T006 | Actual scene/code/data/UI inventory, functional baseline, retain/retire classification, stable IDs/data map, asset gaps, applicable profile migration or clean start |
| 1 Foundation and Guardian | 1A Combate base del cazador | T007-T012 | Input/action ownership, camera, base resources/timing, light/heavy posture, dodge/guard/parry, flask application, Impulso |
| 1 Foundation and Guardian | 1B Primer encuentro con el Guardián | T013-T018 | Unique encounter/arena, both phases, readable cues, transition/break ordering, fresh attempt/reset/result, solo starting-equipment and learning evidence |
| 2 Loop and PM | 2A Refugio y persistencia de cacerías | T019-T024 | Fresh profile access to Guardian, board/vestibule, local metrics/receipt, journal and atomic profile recovery, applicable migration, real Guardian payment and pending-save results |
| 2 Loop and PM | 2B Progresión y equipo del corte local | T025-T030 | Unique PM milestones, 20-node tree, shared caps, smithing/special sword, Réplica and minimal record, fresh-profile win/spend/equip/reassign/restart loop |
| 3 Cooperative slice | 3A Sala privada y combate sincronizado | T031-T036 | Code rooms, individual access and readiness invalidation, host authority, fixed scaling, committed targets/signals, downed/rescue/spectator flow |
| 3 Cooperative slice | 3B Resultados individuales en cooperativo | T037-T042 | Base versus feat participation, personal receipt delivery/saving, disconnect timing, ally/result UI, Guardian with 1/2/3/4 and 80/150 ms evidence |
| 4 Campaign | 4A Campaña y Colmillo del Brezal | T043-T048 | Five-ID access catalog, inactive old difficulty/condition/XP routes, heath/quadruped, charge pairs, personal identity/rewards, Zarpazo/Aliento/amulet, starting-gear and client evidence |
| 4 Campaign | 4B Centinela del Monolito y Verdugo de la Cripta | T049-T054 | Heavy sanctuary, paired waves, core opening, Bastión/Desafío/shield, humanoid cripta reuse, delayed overhead/sweep/corridors, Corte/gauntlets and base-gear victories |
| 4 Campaign | 4C Soberano y cierre de campaña | T055-T060 | Final arena, three phases at 55%/20%, identity/Juramento/armor, all seven slots/five recipes/eight techniques, five-seal/title route, solo starting equipment and independent group progress |
| 5 Stabilization | 5A Maestría y presentación del juego | T061-T066 | Records by size, mastery/merits, profile trophies, panels/HUD, family animation and non-color cues, audio/accessibility/hints, introduction/dossiers/campaign closing |
| 5 Stabilization | 5B Validación y cierre de la primera versión | T067-T072 | Learning/base-combat review, 1-4 cooperative regression at 80/150 ms, save/economy recovery, measured 2/10/30-PM balance, end-to-end PC build, retained acceptance evidence and separate pending polish |

## Applying the source order

- Read the requested task's exact direct prerequisites and verification. Do not infer them from adjacent task numbers or this table. Follow T001-T072 unless the user explicitly changes the work order.
- Existing systems can satisfy a task only after evidence matches the current v0.2 criterion. Record source version with IDs; earlier T047/T101 or Phase_13 reports describe a different checklist and cannot silently close a v0.2 task.
- Keep implementation, static inspection, compilation, edit-mode checks, visual review, user gameplay, standalone, and multiplayer evidence distinct. An explicit request to work out of order does not make missing acceptance pass.
- The local slice already includes real recoverable receipts/payments in 2A and PM/tree/equipment in 2B. Private cooperation follows in 3A/3B; campaign production follows its accepted slice. Readable cues and recovery integrity are required before final polish.
- Reference documents do not authorize task execution, cache deletion, profile resets, builds, or editor sessions. Do not enter or exit Play Mode; runtime interaction is performed manually by the user. T071's PC-build criterion remains pending without the required authorized build and user-run evidence.
- At closure report v0.2 task IDs, implemented scope, actual checks, failures, and pending criteria. Do not mark the DOCX checkboxes as a side effect of implementation.
