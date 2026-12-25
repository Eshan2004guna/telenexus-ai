interface ModulePageProps {
  title: string;
  description: string;
}

export default function ModulePage({
  title,
  description,
}: ModulePageProps) {
  return (
    <section className="module-page">
      <div className="page-heading">
        <h1>{title}</h1>
        <p>{description}</p>
      </div>

      <div className="placeholder-panel">
        <h2>{title}</h2>
        <p>This module is scheduled for implementation.</p>
      </div>
    </section>
  );
}