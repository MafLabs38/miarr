/** The title of a page, under the name of the section it belongs to. */
export function PageTitle({ scope, title }: { scope: string; title: string }) {
  return (
    <div>
      <span className="scope">{scope}</span>
      <h1>{title}</h1>
    </div>
  );
}
