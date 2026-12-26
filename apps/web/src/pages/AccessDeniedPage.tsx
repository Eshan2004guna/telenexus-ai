import {
  ShieldAlert,
  ArrowLeft,
} from "lucide-react";

import { Link } from "react-router-dom";

import "../styles/access-denied.css";

export default function AccessDeniedPage() {
  return (
    <section className="access-denied-page">
      <div className="access-denied-card">
        <div className="access-denied-icon">
          <ShieldAlert size={36} />
        </div>

        <h1>Access denied</h1>

        <p>
          Your account does not have permission
          to access this workspace.
        </p>

        <p className="access-denied-description">
          Contact your system administrator if
          you require additional permissions.
        </p>

        <Link
          to="/overview"
          className="access-denied-button"
        >
          <ArrowLeft size={17} />

          Back to Overview
        </Link>
      </div>
    </section>
  );
}