# Player packs: the + (grade) range

> On the branch `dotnet-version` this page is reference material for the port: it describes the
> Python server, and every script it names is on `develop`.

Updated 2026-12-26. Status: done in code and on `develop` (`8e0419c`, from branch
`claude/project-thread-smr24q`); the user has not reported opening such a pack in the game.

## Request

User, 2026-12-10: "สร้าง pack นักเตะอยากให้กำหนดช่วง + ได้" (when making a player pack, let me set
the + range). Before this, a pack had only a max grade: a "+10" pack gave +1..+10.

## Current state

- A pack (built-in `PACKS` or the admin page's Shop editor, `gamedata/shop.json` `packs`) has
  `grade` (max +N) and now `grade_min` (min +N, empty = +1).
- Opening a pack rolls a grade in `+grade_min .. +grade` (`http_config.pack_grades`). Lower
  grades stay more likely, with the same weight as before (`grade - g + 1`):
  - +1..+5: 33 / 27 / 20 / 13 / 7 %
  - +3..+5: 50 / 33 / 17 %
  - +8..+8: always +8
- The pack price (`pack_ev`) uses the same range, so a narrower, higher range costs more.
- Admin page > Shop > Player packs > Edit: fields "Min grade (+N, empty = +1)" and
  "Max grade (+N)" side by side, in the 6 languages. Saving refuses min > max (`e_grade_range`).
- Draft packs ignore `grade_min`: their cards come at the max grade (the draft screen shows
  prices at one grade). Saving a draft pack stores `grade_min` as empty.
- Existing `shop.json` entries without `grade_min` behave as before (+1..+max).

## Checked

- `pack_grades` on +3..+5 / +1..+5 / +8..+8 / a draft pack, and 30,000 rolls of +3..+5
  (50.0 / 33.6 / 16.3 %), in the cloud container.
- `admin.check_def`: min > max and min without max are refused; min 1 is stored as empty.
- The editor dialog in Chromium with a stubbed API (Thai): both fields show, saving sends
  `grade_min`, no page errors.

## Not done

- Per-grade odds set by hand (e.g. +5 at 10 %) were not asked for; the weights stay linear.
