# External agents and MCP

MynaCAD uses the external agent client as the provider boundary (AORMS-Works does not include the MCP server; its engine copy leaves it out, AORMS-Works/docs/ENGINE-COPY.md). The client owns the model selection, API connection, credentials and approval policy. It can start the existing CAD MCP server and call its tools. A client that only exposes a model API needs an adapter that can discover MCP tools, translate the model's tool calls and return their results.

## Connect a client

Build the CLI from MynaCAD with `cargo build --release -p aad-cli`. Configure a stdio server in the MCP client. For this checkout the configuration is:

```json
{
  "mcpServers": {
    "mynaworks-cad": {
      "command": "D:/repo/MynaWorks/MynaCAD/target/release/aad-cli.exe",
      "args": ["mcp"]
    }
  }
}
```

Set the path to the actual binary if the checkout or Cargo target directory differs. Configure provider credentials in the external client. Start the connection, list the tools, then call `inspect_drawing` to inspect the headless session. For an existing CAD control session, append `--connect` and its loopback host:port. The embedded viewport preview currently has no control listener.

The existing MCP surface covers CAD. A provider-neutral call *from AORMS-Works to a remote agent* would require an outbound MCP client and a server exposing that agent as a tool. This is a future integration. Operations estimates and billing also need explicit MCP tools before an external agent can use those workflows. See [the CAD tool catalog](../MynaCAD/docs/mcp.md).
