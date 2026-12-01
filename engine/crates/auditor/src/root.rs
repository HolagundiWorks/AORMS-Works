//! Locate the AORMS-Works drafting repository root (menu catalog + WinUI sources).

use std::path::{Path, PathBuf};

/// Walk from `start` upward looking for `xtask/data/menu-catalog.txt` and `apps/aorms-winui`.
pub fn find_repo_root(start: &Path) -> Option<PathBuf> {
    let mut cur = start.to_path_buf();
    for _ in 0..64 {
        if cur.join("xtask/data/menu-catalog.txt").is_file() && cur.join("apps/aorms-winui").is_dir() {
            return Some(cur);
        }
        if !cur.pop() {
            break;
        }
    }
    None
}

/// Resolve the repo root: `AORMS_REPO_ROOT`, then cwd, then this crate's manifest parent.
pub fn repo_root_or_err() -> Result<PathBuf, String> {
    if let Ok(env) = std::env::var("AORMS_REPO_ROOT") {
        let p = PathBuf::from(env.trim());
        if p.join("xtask/data/menu-catalog.txt").is_file() {
            return Ok(p);
        }
        return Err(format!("AORMS_REPO_ROOT={} is not an AORMS-Works drafting repo root (missing xtask/data/menu-catalog.txt)", p.display()));
    }
    if let Ok(cwd) = std::env::current_dir()
        && let Some(r) = find_repo_root(&cwd)
    {
        return Ok(r);
    }
    let manifest = Path::new(env!("CARGO_MANIFEST_DIR"));
    if let Some(parent) = manifest.parent().and_then(|p| p.parent())
        && let Some(r) = find_repo_root(parent)
    {
        return Ok(r);
    }
    Err("menu catalogue not found (set AORMS_REPO_ROOT to a checkout that contains xtask/data/menu-catalog.txt)"
        .into())
}

#[cfg(test)]
mod tests {
    use super::*;

    // This workspace carries no menu catalogue: the root is not found and the error says how to point at one.
    #[test]
    fn finds_this_workspace() {
        match repo_root_or_err() {
            Ok(root) => {
                assert!(root.join("xtask/data/menu-catalog.txt").is_file());
                assert!(root.join("apps/aorms-winui").is_dir());
            }
            Err(e) => assert!(e.contains("AORMS_REPO_ROOT"), "{e}"),
        }
    }
}
