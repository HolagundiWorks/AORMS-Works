//! DWG is read by this process, not by the WinUI window. A damaged file can abort the reader;
//! that must not take the open drawings with it. The host starts this program with
//! `--aorms-dwg-worker` and passes the file on standard input.

fn main() {
    aorms_dwg::isolated::run_worker_if_requested();
}
