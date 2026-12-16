# Sources for nbParking (DRAFT)

nbParking is a guidance tool. It lays out a car park with default values taken from the Danish documents below, and tells you which document and section each value and check comes from. It doesn't ship copies of these documents: it links to them, and the date in the Checked column is when the link and the version were last checked. Always read the current original, and treat every layout as a sketch to be checked by the project's own advisers.

This is a draft for review before any code is written. Once `ParkingSources.cs` exists, keep this list in sync with it.

Status words used below:
- **Krav**: binding. Laws and bekendtgørelser, including BR18 itself. Several BR18 accessibility rules are written as "Kravet anses som opfyldt, når…": a deemed-to-satisfy solution, binding unless another solution is documented.
- **Vejl.**: official guidance from Social- og Boligstyrelsen (BR18 vejledninger, præ-accepterede løsninger). Following a pre-accepted fire solution in full puts the building in brandklasse 1–2; departing from it needs a fire consultant.
- **Anbef.**: recommendation in the Vejregler. Vejdirektoratet states the vejregler are not legally binding unless made a condition of a permit or contract.

Nothing here makes a layout approved. The number of spaces is set by the kommune, and fire design beyond the pre-accepted solutions needs a certified fire consultant (certificeret brandrådgiver).

## Sources

| Document | Covers | Status | Version | Checked | Link |
|----------|--------|--------|---------|---------|------|
| BR18 kap. 2 Adgangsforhold, §§ 48–62 | Access routes from parking | Krav | "BR18 (Aktuelt)" | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/tekniske-bestemmelser/02/krav) |
| BR18 kap. 5 Brand, §§ 82–158, incl. Bilag 1 tabel 1–2 | Fire: use categories, risk classes, lighting, sprinklers, smoke venting | Krav | Aktuelt | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/tekniske-bestemmelser/05/krav/) |
| BR18 kap. 20 Ubebyggede arealer, §§ 393–402 | Parking, accessible spaces | Krav | Aktuelt | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/tekniske-bestemmelser/20/krav) |
| BR18 kap. 22 Ventilation, § 448 | Garage ventilation | Krav | Aktuelt | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/tekniske-bestemmelser/22/krav) |
| BR18 kap. 27 Brandklasser, §§ 490–493 | Fire classes | Krav | Aktuelt | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/ovrige-bestemmelser/27/krav/) |
| BEK nr 1399 af 12/12/2019 (BR18) | The legal text of BR18, with amendments up to BEK 1485/2025 | Krav | Gældende | 2026-12-03 | [retsinformation.dk](https://www.retsinformation.dk/eli/lta/2019/1399) |
| Vejledning til kommunerne om krav til parkering i forbindelse med byggeri | Number of spaces, accessible and van spaces | Vejl. | Revised May 2018 | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/administrative-bestemmelser/brv/vejledning-om-parkering/) |
| Vejledning i kommunernes stikprøvekontrol i tilgængelighed | Accessible spaces in practice | Vejl. | No date | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/administrative-bestemmelser/brv/stikprovekontrol-tilgaengelighed/) |
| Bilag 9 – Præ-accepterede løsninger for brandsikring af bygningsafsnit med garageanlæg | Fire in car parks: escape distances, exits, fire sections | Vejl. | 01-02-2019 | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/tekniske-bestemmelser/05/vejledninger/generel_brand/bilag-9-garageanlaeg/garageanlaeg/) |
| Bilag 3 – Præ-accepterede løsninger, kontorer mv. | Escape stairs and corridors (Bilag 9 refers to it for AK 1) | Vejl. | 1.2, 29-10-2021 | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/tekniske-bestemmelser/05/vejledninger/generel_brand/bilag-3-kontorbygninger/kontorbygninger/) |
| Vejledning kap. 5 – Redningsberedskabets indsatsmuligheder | Fire brigade access, hose distances, smoke venting | Vejl. | 1.3, 04-03-2021 | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/tekniske-bestemmelser/05/vejledninger/generel_brand/kapitel-5/) |
| Bilag 12 – Brandtekniske installationer | Smoke zones, sprinklers | Vejl. | 1.1, 08-03-2021 | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/tekniske-bestemmelser/05/vejledninger/generel_brand/brandtekniske-installationer/brandtekniske-installationer/) |
| BEK nr 181 af 05/03/2020 (ladestanderbekendtgørelsen) | EV charging | Krav | Gældende | 2026-12-03 | [retsinformation.dk](https://www.retsinformation.dk/eli/lta/2020/181) |
| Vejledning til ladestanderbekendtgørelsen | EV charging, explained | Vejl. | Updated 1 July 2020 | 2026-12-03 | [bygningsreglementet.dk](https://www.bygningsreglementet.dk/media/534luuaa/vejledning-om-laderstander.pdf) |
| Draft Ladepunktbekendtgørelse (hearing 71052) | Proposed new EV rules. Not adopted on 2026-12-03, not used. | Draft | Consultation Feb–Mar 2026 | 2026-12-03 | [hoeringsportalen.dk](https://hoeringsportalen.dk/Hearing/Details/71052) |
| Planloven, LBK nr 572 af 29/05/2024 | Lokalplan sets the number of spaces (§ 15 stk. 2 nr. 10), parking funds (§ 21) | Krav | Gældende | 2026-12-03 | [retsinformation.dk](https://www.retsinformation.dk/eli/lta/2024/572) |
| BEK nr 426 af 13/04/2023 om anvendelse af vejafmærkning | Accessible space width (§ 202), height signs | Krav | Gældende | 2026-12-03 | [retsinformation.dk](https://www.retsinformation.dk/eli/lta/2023/426) |
| Vejregler: Anlæg for parkering og standsning i byer | Stalls, aisles, ramps, clear heights, accessible spaces. Replaces the 2018 edition. | Anbef. | October 2023, in effect 10 Nov 2023 | 2026-12-03 | [vejregler.dk](https://vejregler.dk/h/7e0fba84-06dd-483b-898a-c7b3e3affaa1/5e8376a2c90c4b528d51e7dceac5f9ef?showExact=true) |
| Vejregler: Grundlag for udformning af trafikarealer | Type vehicle, clearances to walls | Anbef. | September 2023, corrections up to 18 Dec 2025 | 2026-12-03 | [vejregler.dk](https://vejregler.dk/api/Portals(6a8179a8-e164-4fc9-a59b-191699ffa1ee)/Documents/Variant(Pdf)/Content/h/7e0fba84-06dd-483b-898a-c7b3e3affaa1/9868b6a4799b4f3181053dab239872c3) |
| DS-Håndbog 186 (BR18's accessibility requirements compared with DS/ISO 21542) | Accessibility, referred to by BR18's parking guidance | Paid standard | — | 2026-12-03 | [Dansk Standard](https://www.ds.dk) |

Not used, mentioned in the guide only: DBI/Teknologisk Institut, "Brandsikkerhed i garageanlæg…" (2022), industry advice on EVs in garages. There is no Danish rule on EVs in car parks from a fire point of view.

## Rules in nbParking

Page numbers: P23 = Vejregler parkering 2023, GRUND = Vejregler grundlag 2023, B9 = Bilag 9. "Default" means a setting the user can change; the window says when values differ from the defaults (as nbAF does).

### Stalls and aisles

| Source | Rule | Status | In nbParking (planned) |
|--------|------|--------|------------------------|
| P23 § 4.3, fig. 4.6 p.37 | 90° stall 2.5 × 5.0 m (5.2 m to the outside of the 0.1 m line); aisle 7.0 m (open stall ends) or 6.9 m (closed). Double row 10.3 m. | Anbef. | Default stall and aisle. |
| P23 fig. 4.6, 4.9 p.37–40 | 60°: 2.5 × 5.0, aisle 4.0, row depth 5.9. 45°: aisle 3.5 (3.0 without snow/towing), depth 5.6. 30°: 2.4 wide, aisle 3.5 (2.5), depth 4.9. 75°: aisle 5.5. Parallel 2.0 × 5.0 (+2.0 m gap), lane 2.3. | Anbef. | Angled stalls in a later version; values kept in the rules table. |
| P23 p.33 | Angled parking normally one-way, 90° two-way. Parking aisles no more than 40–50 m long, preferably shorter. | Anbef. | Aisle direction follows the angle. Check: aisle longer than 50 m. |
| P23 p.35 | Stall next to a wall: +0.5 m width. Comfort width 2.6 m; 3.5 m for fully open doors. | Anbef. | Wider stall at walls by default. Comfort width as an option. |
| P23 p.34–35 | Column on the stall line near the aisle or the door zone: +0.3 m, plus the column's own width if it intrudes. Columns at the far end of the stall need nothing extra. | Anbef. | Grid-aware solver places columns at the stall ends where it can; otherwise widens the stall. |
| P23 § 4.7.2 p.47 | Vans: 3.0 × 5.5 m (≈85 % of vans) or 3.0 × 6.0 m (≈95 %), aisle 8.0 m. | Anbef. | Optional stall type. |
| P23 fig. 4.14 p.46 | Motorcycle 1.4 × 2.0 m (read from drawing). | Anbef. | Optional, later. |
| P23 § 4.21 p.71 | Crossfall on parking areas at most 25 ‰. | Anbef. | Note in the guide (plan tool doesn't model falls). |
| GRUND p.38; P23 § 1.2 | Type vehicle PV 4.80 × 1.85 m, wheelbase 2.75 m. About 10 % of cars sold are larger. | Anbef. | Used for turning checks. |
| P23 fig. 4.29 p.61 | Car turning without reversing: R1 min 6.0 m, R3 10.0 m. | Anbef. | Check at aisle ends and corners. |

### Accessible spaces

| Source | Rule | Status | In nbParking (planned) |
|--------|------|--------|------------------------|
| BR18 § 401 stk. 1 | "Et passende antal" spaces usable by accessible vehicles. No ratio or minimum is given anywhere in BR18. | Krav | Number entered by the user (agreed with the kommune). No default ratio is invented. |
| BR18 § 401 stk. 2 nr. 1 | Usable area 3.5 × 5.0 m, as near the entrance as possible. | Krav (deemed-to-satisfy) | Accessible stall 3.5 × 5.0 m. Placed nearest the core/exit chosen by the user. |
| BR18 § 401 stk. 2 nr. 2–3 | Firm, even surface; level change to the access area max 2.5 cm. | Krav | Note in the guide. |
| BEK 426/2023 § 202 stk. 2 | Signed accessible space at least 3.5 m wide; may be 1 m narrower where an equal adjoining area can be used to get out. | Krav | Matches the 3.5 m default; shared access zone in a later version. |
| BR18 vejledning om parkering, section 1 | At least one space 4.5 × 8.0 m (minibus with rear lift) where accessible spaces are provided. | Vejl. | One van space by default when any accessible spaces are asked for. |
| P23 § 4.4, fig. 4.12 p.42–45 | Lift-van space 4.5 × 9.0 m; within 30 m of the entrance; slope ≤ 25 ‰; signed clear height ≥ 2.6 m. | Anbef. | Check: accessible space more than 30 m from the chosen entrance. **Note** P23 says 9.0 m, the BR18 guidance 8.0 m: default 8.0 (BR18), option 9.0. |
| BR18 § 49 stk. 2 | Route from parking to the building at least 1.3 m wide. | Krav | Check on the walkway to the core, later. |
| BR18 § 402 | Detached single-family houses and summer houses are exempt. | Krav | Guide only. |

### Ramps and clear height

| Source | Rule | Status | In nbParking (planned) |
|--------|------|--------|------------------------|
| P23 § 4.13 p.57 | Gradient at most 150 ‰ indoors, 100 ‰ outdoors (150 ‰ if heated). | Anbef. | Default 150 ‰ (indoor). Ramp length computed from level difference. |
| P23 fig. 4.23 p.58 | Transitions at half the ramp gradient, at least 3.5 m long for cars, top and bottom (or a vertical curve). | Anbef. | Drawn and dimensioned at both ends. |
| P23 p.57 | Waiting area of one vehicle length at top and bottom, at most 25 ‰. No stalls directly next to the ramp. | Anbef. | Kept free in the layout. |
| P23 § 4.12.2 p.56 | Ramp width 5.0 m two-way, 3.5 m one-way. | Anbef. | Defaults. |
| GRUND fig. 6.17 p.61 | Clearance to a continuous wall: recommended 1.0 m, minimum 0.5 m (cross-referenced from P23 for ramps; using it per side is our reading). | Anbef. | Default 0.5 m per side between lane and ramp wall, flagged as interpretation. |
| P23 § 4.14.2 p.59 | Spiral ramp: lane ≥ 3.5 m, outer radius of driven area ≥ 10.0 m, gradient ≤ 150 ‰ at the inner edge, crossfall ≈ 40 ‰. | Anbef. | Curved ramp in a later version. |
| P23 p.58, § 4.4 p.45 | Clear height recommended 2.6 m, minimum 2.1 m; 3.0 m desirable for ambulances. A signed 2.6 m needs ≥ 2.8 m structural clear height. Most car parks are signed 1.9–2.1 m. | Anbef. | Entered as data; shown in the schedule. Plan tool doesn't check heights. |
| BEK 426/2023 § 89 (as quoted in P23) | Height signs at least 0.20 m below the actual clear height. | Krav | Guide only. |

### Fire (plan layout, pre-accepted solutions)

| Source | Rule | Status | In nbParking (planned) |
|--------|------|--------|------------------------|
| BR18 Bilag 1 tabel 2; § 493 | Risikoklasse 1–3 allow at most 1 storey below ground, floor at most 5.0 m below. Deeper is RK 4: brandklasse 4, certified consultant. | Krav | Warning when the user sets a level deeper than 1 storey / 5.0 m. |
| B9 § 1.2 p.5 | Bilag 9 covers garages in AK 1 and AK 3, cars ≤ 3,500 kg, no automated/stacked parking. | Vejl. | Guide: scope of the checks. |
| B9 § 2.3.2.2 p.12–15 | Walking distance in a fire cell at most 45 m. Dead ends count 1.5×, except dead ends between stalls up to 5 m. Measured along the middle of the aisle; on ramps along the slope. | Vejl. | Check: walking distance from every stall to the nearest exit (graph along aisles). |
| B9 § 2.3.2.1 p.11 | Levels linked by ramps are one room, one fire cell. | Vejl. | Multi-level, later. |
| B9 § 2.3.2.3 p.16 | Fire cell ≤ 150 m²: 1 exit (with rescue openings). ≤ 600 m²: 2 exits to the same escape route. > 600 m²: at least 2 exits to independent escape routes. | Vejl. | Check: number of exits (cores/exits marked by the user) against area. |
| B9 p.17; Bilag 3 § 2.3.6 | At most 60 m walking distance between escape stairs. | Vejl. | Check between cores. |
| B9 p.10, 17–18 | The vehicle entrance can count as an exit if it opens without key or card. | Vejl. | Option: count the ramp entrance as an exit. |
| B9 tabel 4.1 p.26 | Garage is its own fire section. Max section area: 2,000 m² unsprinklered (AK 3 multi-storey 1,000 m²), 10,000 m² sprinklered. | Vejl. | Info: area against limits; user states sprinklers yes/no. |
| BR18 § 96 | Escape route lighting above 600 m²; panic lighting above 2,000 m². | Krav | Info in the schedule. |
| BR18 § 122–123; B9 tabel 4.4 p.32 | Rooms > 1,000 m² need automatic brandventilation or sprinklers. Sprinkler thresholds by AK and area; open ramps linking > 10,000 m². | Krav / Vejl. | Info. |
| B9 p.32 | Open-deck alternative: openings ≥ 5 % of storey area and nowhere more than 12 m from an opening. | Vejl. | Later (open decks). |
| BR18 § 132; Vejl. kap. 5 § 5.8 p.37–38 | Smoke venting for the fire brigade: openings > 0.5 % of floor area, or 6 air changes per hour mechanically. | Krav / Vejl. | Info. |
| Vejl. kap. 5 § 5.2.1 p.6–7 | Hose distance from the fire brigade road ≤ 80 m (≤ 120 m in small buildings); with risers ≤ 60 m walk from the stair door. | Vejl. | Later. |
| — | EVs: no Danish rule on EV parking or chargers in garages (the ministry has said the current rules are adequate). DBI advice is not binding. | — | Guide only. |

### Number of spaces, charging, ventilation

| Source | Rule | Status | In nbParking (planned) |
|--------|------|--------|------------------------|
| Planloven § 15 stk. 2 nr. 10; BR18 §§ 394, 399–400 | The lokalplan or, failing that, the kommune in the building permit sets the number of spaces (it can be 0). | Krav | Target number is user input; the schedule shows target vs achieved. |
| BEK 181/2020 § 5 | New residential > 10 spaces: ducting for all spaces. New non-residential > 10 spaces: ≥ 1 charger and ducting for ≥ 1 in 5 spaces. | Krav | EV count computed from building use and total spaces; EV stalls marked. |
| BEK 181/2020 §§ 3–4 | Major renovation and existing non-residential rules. | Krav | Option, later. |
| Draft Ladepunktbekendtgørelse (hearing 71052) | Proposed stricter rules (e.g. 1 charging point per 5 spaces above 5 spaces). Not adopted as of 2026-12-03. | Draft | Not used. Check again before release. |
| BR18 § 448 | Garages over 150 m² need their own ventilation able to remove explosive vapours and carbon monoxide. | Krav | Info. |

When a source is updated: check the link and version, update the dates here and in `ParkingSources.cs`, and check the defaults in `ParkingRules.cs` and the tables above.
