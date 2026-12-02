//! Command names from the CAD toolkit's earlier name (owner answer D-3; listed in AORMS-Hub `docs/LEGACY-NAMES.md`). Typed names,
//! scripts and saved settings that still use them reach the current command through [`current_id`]; no command is registered under
//! them and nothing writes them.

/// Earlier command name → current command id.
const LEGACY_COMMANDS: &[(&str, &str)] = &[
    ("hcwaudit2", "stdaudit"),
    ("hcwaxis", "grid.axis"),
    ("hcwbeams", "beams"),
    ("hcwbyblock", "stdbyblock"),
    ("hcwclean", "wall.clean"),
    ("hcwcolsched", "column.schedule"),
    ("hcwcolumn", "column.place"),
    ("hcwdoor", "wall.door"),
    ("hcwelev", "elevation.marker"),
    ("hcwfloors", "floors"),
    ("hcwinfo", "stdinfo"),
    ("hcwlayer", "stdlayers"),
    ("hcwlayers", "stdlayers"),
    ("hcwlegend", "stdlegend"),
    ("hcwlevel", "level.mark"),
    ("hcwlevels", "levels"),
    ("hcwlevelsched", "level.schedule"),
    ("hcwlift", "lift.shaft"),
    ("hcwlintel", "lintel.draw"),
    ("hcwlock", "stdlock"),
    ("hcwmove", "stdmove"),
    ("hcwnorth", "north.arrow"),
    ("hcwopensched", "openings.table"),
    ("hcwopenstd", "openings.std"),
    ("hcwopensync", "openings.sync"),
    ("hcwproject", "project"),
    ("hcwrail", "rail.draw"),
    ("hcwreset", "stdreset"),
    ("hcwroom", "room"),
    ("hcwroomarea", "rarea"),
    ("hcwsched", "schedule"),
    ("hcwschedule", "stdschedule"),
    ("hcwsection", "section.marker"),
    ("hcwslope", "slope.arrow"),
    ("hcwunlock", "stdunlock"),
    ("hcwwall", "wall.draw"),
    ("hcwwindow", "wall.window"),
];

/// The layer-set name the earlier toolkit used for the standard set.
pub(crate) const LEGACY_STANDARD_SET: &str = "hcw";

/// The current id for an earlier command name; any other name is returned unchanged. `id` is lower case.
pub(crate) fn current_id(id: &str) -> &str {
    LEGACY_COMMANDS.iter().find(|(old, _)| *old == id).map_or(id, |(_, new)| new)
}

#[cfg(test)]
mod tests {
    #[test]
    fn every_earlier_name_reaches_a_registered_command() {
        for (old, new) in super::LEGACY_COMMANDS {
            assert_eq!(super::current_id(old), *new);
            assert!(crate::cmd::find_command(old).is_some_and(|c| c.id == *new), "{old} -> {new}");
            assert!(crate::cmd::find_command(new).is_some(), "{new} is registered");
            assert_eq!(crate::cmd::resolve_alias(&old.to_ascii_uppercase()), *new);
        }
    }
}
