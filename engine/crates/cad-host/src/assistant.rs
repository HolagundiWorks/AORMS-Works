//! Compatibility responses for the retired local assistant ABI.
use aorms_cad::Session;

pub struct Desk;

impl Desk {
    pub fn new() -> Self {
        Self
    }
    pub fn phase(&self) -> &'static str {
        "idle"
    }
    pub fn confirming(&self) -> bool {
        false
    }
    pub fn busy(&self) -> bool {
        false
    }
    pub fn prompt(&self) -> &str {
        ""
    }
    pub fn partial(&self) -> &str {
        ""
    }
    pub fn model_status(&self) -> &'static str {
        "External agent via MCP"
    }
    pub fn ask(&mut self, session: &mut Session, _text: &str) -> Result<(), String> {
        let message = "Use an external assistant connected to aorms-cli mcp.";
        session.echo(message.to_string());
        Err(message.to_string())
    }
    pub fn confirm(&mut self, _session: &mut Session, _accepted: bool) {}
    pub fn stop(&mut self, _session: &mut Session) {}
    pub fn poll(&mut self, _session: &mut Session) {}
}
