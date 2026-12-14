
import { useEffect, useState } from "react";

import {
  Database,
  Table2,
  Layers,
  RefreshCw,
  CheckCircle2,
  AlertCircle
} from "lucide-react";

import api from "../services/api";
import "./DataSources.css";

function DataSources() {
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  async function loadSources() {
    setLoading(true);
    setError("");

    try {
      const response = await api.get("/data-sources");
      setData(response.data);
    } catch {
      setData(null);
      setError(
        "Unable to connect to the enterprise database."
      );
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    loadSources();
  }, []);

  function formatNumber(number) {
    return Number(number).toLocaleString("en-IN");
  }

  return (
    <section className="sources-page">

      <div className="sources-header">
        <div>
          <h1>Data Sources</h1>
          <p>
            Enterprise data inventory and connection status
          </p>
        </div>

        <button
          className="sources-refresh"
          onClick={loadSources}
          disabled={loading}
        >
          <RefreshCw size={16} />
          Refresh
        </button>
      </div>

      {loading && (
        <div className="source-panel">
          Connecting to enterprise database...
        </div>
      )}

      {error && (
        <div className="source-error">
          <AlertCircle size={20} />
          {error}
        </div>
      )}

      {!loading && data && (
        <>

          <div className="database-status">
            <CheckCircle2 size={18} />
            MySQL database connected — Read Only
          </div>

          <div className="source-kpis">

            <div className="source-kpi">
              <Database size={23} />
              <span>Database Engine</span>
              <strong>{data.engine}</strong>
            </div>

            <div className="source-kpi">
              <Table2 size={23} />
              <span>Total Tables</span>
              <strong>{data.totalTables}</strong>
            </div>

            <div className="source-kpi">
              <Layers size={23} />
              <span>Total Records</span>
              <strong>
                {formatNumber(data.totalRecords)}
              </strong>
            </div>

          </div>

          <div className="source-panel">

            <h3>Structured Data Sources</h3>

            <div className="source-table-wrapper">

              <table className="source-table">

                <thead>
                  <tr>
                    <th>Data Source</th>
                    <th>Table Name</th>
                    <th>Records</th>
                    <th>Status</th>
                  </tr>
                </thead>

                <tbody>
                  {data.sources.map(source => (
                    <tr key={source.table}>
                      <td>{source.name}</td>

                      <td>
                        <code>{source.table}</code>
                      </td>

                      <td>
                        {formatNumber(source.records)}
                      </td>

                      <td>
                        <span className="source-available">
                          Available
                        </span>
                      </td>
                    </tr>
                  ))}
                </tbody>

              </table>

            </div>

          </div>

          <div className="source-panel">

            <h3>Dataset Information</h3>

            <div className="metadata-grid">

              <div>
                <span>Database</span>
                <strong>{data.database}</strong>
              </div>

              <div>
                <span>Dataset Type</span>
                <strong>
                  {data.synthetic
                    ? "Synthetic Enterprise Data"
                    : "Enterprise Data"}
                </strong>
              </div>

              <div>
                <span>Start Date</span>
                <strong>
                  {data.startDate.replace("T", " ")}
                </strong>
              </div>

              <div>
                <span>Snapshot Cutoff</span>
                <strong>
                  {data.snapshotCutoff.replace("T", " ")}
                </strong>
              </div>

              <div>
                <span>Timezone</span>
                <strong>{data.timezone}</strong>
              </div>

              <div>
                <span>Access Permissions</span>
                <strong>{data.accessMode}</strong>
              </div>

            </div>

          </div>

        </>
      )}

    </section>
  );
}

export default DataSources;
