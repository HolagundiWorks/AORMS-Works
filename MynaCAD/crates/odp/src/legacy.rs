//! The project file's extension and the import of a project file from before the .acly format (AORMS-Works `docs/ACLY-PROJECT-FILE.md`).
//!
//! A project file is `<name>.acly`. Only the extension changed: the contents (tables, `meta.format`, version, revision log) are those of the
//! `.osp` files written before. An `.osp` is never opened as a project; [`import_legacy`] writes a checked `.acly` copy beside it and leaves the
//! `.osp` untouched (read as immutable when it has no write-ahead log, so SQLite leaves no files beside it).

use std::collections::BTreeMap;
use std::path::{Path, PathBuf};

use rusqlite::{Connection, OpenFlags, OptionalExtension, params};

use crate::{Error, FORMAT, Result, VERSION};

/// The extension of a project file, without the dot.
pub const EXTENSION: &str = "acly";
/// The extension project files had before the .acly format. Such a file is imported, not opened.
pub const LEGACY_EXTENSION: &str = "osp";

fn has_extension(path: &Path, ext: &str) -> bool {
    path.extension().is_some_and(|e| e.eq_ignore_ascii_case(ext))
}

/// True for a project file path (`.acly`). Nothing is read.
pub fn is_project_path(path: &Path) -> bool {
    has_extension(path, EXTENSION)
}

/// True for a project file from before the .acly format (`.osp`). Nothing is read.
pub fn is_legacy_path(path: &Path) -> bool {
    has_extension(path, LEGACY_EXTENSION)
}

/// The `.acly` an `.osp` imports to: the same folder and name.
pub fn import_target(legacy: &Path) -> PathBuf {
    legacy.with_extension(EXTENSION)
}

/// A `file:` URI for SQLite: forward slashes, everything but unreserved characters and `/` and `:` percent-encoded.
fn file_uri(path: &Path) -> String {
    let text = path.to_string_lossy().replace('\\', "/");
    let mut out = String::from("file://");
    if !text.starts_with('/') {
        out.push('/');
    }
    for b in text.bytes() {
        if b.is_ascii_alphanumeric() || matches!(b, b'-' | b'.' | b'_' | b'~' | b'/' | b':') {
            out.push(char::from(b));
        } else {
            out.push_str(&format!("%{b:02X}"));
        }
    }
    out
}

/// Open the `.osp` read-only, leaving nothing beside it when that is safe: with no write-ahead log the file is complete and no one has it open in
/// WAL mode, so it is read as immutable; with a log, its contents must be read too, so it is opened read-only as usual.
fn open_source(path: &Path) -> Result<Connection> {
    let mut wal = path.as_os_str().to_owned();
    wal.push("-wal");
    if Path::new(&wal).exists() {
        return Ok(Connection::open_with_flags(path, OpenFlags::SQLITE_OPEN_READ_ONLY | OpenFlags::SQLITE_OPEN_NO_MUTEX)?);
    }
    let uri = format!("{}?immutable=1", file_uri(path));
    Ok(Connection::open_with_flags(uri, OpenFlags::SQLITE_OPEN_READ_ONLY | OpenFlags::SQLITE_OPEN_URI | OpenFlags::SQLITE_OPEN_NO_MUTEX)?)
}

fn meta(conn: &Connection, key: &str) -> Option<String> {
    conn.query_row("SELECT value FROM meta WHERE key = ?1", params![key], |r| r.get(0)).optional().ok().flatten()
}

/// Rows per table (every table but SQLite's own).
fn counts(conn: &Connection) -> Result<BTreeMap<String, i64>> {
    let mut st = conn.prepare("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name")?;
    let names: Vec<String> = st.query_map([], |r| r.get(0))?.collect::<std::result::Result<_, _>>()?;
    let mut out = BTreeMap::new();
    for name in names {
        let n: i64 = conn.query_row(&format!("SELECT count(*) FROM \"{}\"", name.replace('"', "\"\"")), [], |r| r.get(0))?;
        out.insert(name, n);
    }
    Ok(out)
}

fn remove_with_sidecars(path: &Path) {
    for suffix in ["", "-wal", "-shm", "-journal"] {
        let mut p = path.as_os_str().to_owned();
        p.push(suffix);
        let _ = std::fs::remove_file(PathBuf::from(p));
    }
}

/// Import `legacy` (an `.osp`) as `<name>.acly` beside it and return that path. Nothing is written when it fails: the source is not a project
/// file, it is too new, the `.acly` already exists ("open it instead"), or the copy does not check out (same project ID and row counts, integrity).
pub fn import_legacy(legacy: &Path) -> Result<PathBuf> {
    let name = legacy.file_name().map(|n| n.to_string_lossy().into_owned()).unwrap_or_default();
    if !is_legacy_path(legacy) {
        return Err(Error::Import(format!("{name} is not an .osp project file")));
    }
    if !legacy.exists() {
        return Err(Error::Import(format!("{name} was not found")));
    }
    let target = import_target(legacy);
    let target_name = target.file_name().map(|n| n.to_string_lossy().into_owned()).unwrap_or_default();
    if target.exists() {
        return Err(Error::Import(format!(
            "{target_name} already exists beside {name} (an earlier import, or another project of that name); open it instead, nothing was written"
        )));
    }
    let dir = target.parent().map(Path::to_path_buf).unwrap_or_default();
    let stem = target.file_stem().map(|s| s.to_string_lossy().into_owned()).unwrap_or_default();
    let tmp = dir.join(format!(".{stem}.{}.import-tmp", std::process::id()));
    remove_with_sidecars(&tmp);
    let result = (|| -> Result<()> {
        let (project_id, before) = {
            let src = open_source(legacy).map_err(|_| Error::NotAProject(format!("{name} is not a SQLite file")))?;
            let format = meta(&src, "format");
            if !matches!(format.as_deref(), Some(FORMAT) | Some("osas-project")) {
                return Err(Error::NotAProject(format!("{name}: its format is {format:?}")));
            }
            let version: i64 = meta(&src, "version").and_then(|v| v.parse().ok()).unwrap_or(0);
            if version > VERSION {
                return Err(Error::TooNew(version));
            }
            let counts = counts(&src)?;
            src.execute("VACUUM INTO ?1", params![tmp.to_string_lossy().as_ref()])?;
            (meta(&src, "project_id").unwrap_or_default(), counts)
        };
        {
            let copy = Connection::open(&tmp)?;
            copy.pragma_update(None, "journal_mode", "WAL")?;
            if meta(&copy, "project_id").unwrap_or_default() != project_id {
                return Err(Error::Import("the copy did not check out (its project ID differs); nothing was written".into()));
            }
            if counts(&copy)? != before {
                return Err(Error::Import("the copy did not check out (its tables differ); nothing was written".into()));
            }
            let check: String = copy.query_row("PRAGMA integrity_check", [], |r| r.get(0))?;
            if !check.eq_ignore_ascii_case("ok") {
                return Err(Error::Import(format!("the copy did not check out ({check}); nothing was written")));
            }
        }
        if target.exists() {
            return Err(Error::Import(format!("{target_name} appeared while importing; nothing was written")));
        }
        std::fs::rename(&tmp, &target)?;
        Ok(())
    })();
    remove_with_sidecars(&tmp);
    result.map(|()| target)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::Odp;

    fn sha(path: &Path) -> String {
        crate::sha256_hex(&std::fs::read(path).unwrap())
    }

    /// An `.osp` written the way both programs wrote project files before the .acly format, with the log folded in: its path, project ID and revision.
    fn legacy_with_meta(dir: &Path, name: &str) -> (PathBuf, String, i64) {
        let path = dir.join(name);
        let mut odp = Odp::create(&path, "House").unwrap();
        let mut e = odp.edit().unwrap();
        e.put_drawing("a.dxf", "dxf", b"legacy drawing").unwrap();
        e.put_project_doc("{\"name\":\"legacy\"}").unwrap();
        e.commit().unwrap();
        odp.checkpoint().unwrap();
        let m = odp.meta().unwrap();
        drop(odp);
        (path, m.project_id, m.revision)
    }

    fn legacy(dir: &Path, name: &str) -> PathBuf {
        legacy_with_meta(dir, name).0
    }

    #[test]
    fn extensions_are_told_apart_without_reading() {
        assert!(is_project_path(Path::new("C:/p/House.ACLY")));
        assert!(!is_project_path(Path::new("C:/p/House.osp")));
        assert!(is_legacy_path(Path::new("C:/p/House.osp")));
        assert_eq!(import_target(Path::new("C:/p/House.osp")), PathBuf::from("C:/p/House.acly"));
    }

    #[test]
    fn an_osp_imports_as_a_checked_copy_and_is_left_as_it_was() {
        let dir = tempfile::tempdir().unwrap();
        let (osp, id, revision) = legacy_with_meta(dir.path(), "My House #1.osp");
        let before = sha(&osp);

        let acly = import_legacy(&osp).unwrap();

        assert_eq!(acly, dir.path().join("My House #1.acly"));
        assert_eq!(sha(&osp), before, "the .osp is never written");
        assert!(!dir.path().join("My House #1.osp-wal").exists() && !dir.path().join("My House #1.osp-shm").exists());
        let copy = Odp::open(&acly).unwrap();
        let m = copy.meta().unwrap();
        assert_eq!(m.project_id, id);
        assert_eq!(m.revision, revision);
        assert_eq!(copy.project_doc().unwrap().as_deref(), Some("{\"name\":\"legacy\"}"));
        assert_eq!(copy.drawing_names().unwrap(), vec!["a.dxf".to_string()]);
        assert!(std::fs::read_dir(dir.path()).unwrap().flatten().all(|e| !e.file_name().to_string_lossy().contains("import-tmp")));
    }

    #[test]
    fn an_existing_acly_is_not_overwritten() {
        let dir = tempfile::tempdir().unwrap();
        let osp = legacy(dir.path(), "House.osp");
        std::fs::write(dir.path().join("House.acly"), b"someone else's").unwrap();
        let err = import_legacy(&osp).unwrap_err().to_string();
        assert!(err.contains("open it instead"), "{err}");
        assert_eq!(std::fs::read(dir.path().join("House.acly")).unwrap(), b"someone else's");
    }

    #[test]
    fn a_file_that_is_not_a_project_writes_nothing() {
        let dir = tempfile::tempdir().unwrap();
        let osp = dir.path().join("Notes.osp");
        std::fs::write(&osp, b"not a database").unwrap();
        assert!(import_legacy(&osp).is_err());
        assert!(!dir.path().join("Notes.acly").exists());
        assert!(import_legacy(&dir.path().join("plan.dxf")).is_err());
    }

    #[test]
    fn changes_still_only_in_the_log_are_imported() {
        let dir = tempfile::tempdir().unwrap();
        let osp = legacy(dir.path(), "House.osp");
        let mut writer = Odp::open(&osp).unwrap();
        let mut e = writer.edit().unwrap();
        e.put_project_doc("{\"name\":\"only in the log\"}").unwrap();
        e.commit().unwrap();
        assert!(dir.path().join("House.osp-wal").metadata().unwrap().len() > 0);
        let acly = import_legacy(&osp).unwrap();
        drop(writer);
        assert_eq!(Odp::open(&acly).unwrap().project_doc().unwrap().as_deref(), Some("{\"name\":\"only in the log\"}"));
    }

    #[test]
    fn file_uris_are_encoded() {
        assert_eq!(file_uri(Path::new("/tmp/My House #1.osp")), "file:///tmp/My%20House%20%231.osp");
        assert_eq!(file_uri(Path::new("C:\\Work\\a.osp")), "file:///C:/Work/a.osp");
    }
}
