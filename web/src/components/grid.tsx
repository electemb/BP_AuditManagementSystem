"use client";

import { useMemo, useState, type ReactNode } from "react";
import { Menu, PickList, type MenuItem } from "./overlay";
import { Button, Empty, Icon } from "./ui";

// The list used on every index screen: tabs with counts, search, filters, column chooser,
// export, sorting, paging and row actions. On a phone each row becomes a labelled card.

export type GridColumn<T> = {
  key: string;
  label: string;
  /** The plain value: what search, sort, filters and export use. */
  value: (row: T) => string | number;
  /** What is shown, when it differs from the plain value. */
  render?: (row: T) => ReactNode;
  right?: boolean;
  noSort?: boolean;
  /** Hidden until chosen in the column list. */
  hidden?: boolean;
};

export type GridRowAction = Exclude<MenuItem, "-">;

type Props<T> = {
  name: string;
  rows: T[];
  rowId: (row: T) => string;
  columns: GridColumn<T>[];
  placeholder?: string;
  sort?: [key: string, direction: 1 | -1];
  segments?: { label: string; test?: (row: T) => boolean }[];
  filters?: { key: string; label: string }[];
  /** Row actions. A pencil or bin icon is shown on the row; the rest go in the three-dot menu. */
  actions?: (row: T) => (GridRowAction | false | null | undefined)[];
  onOpen?: (row: T) => void;
  empty?: [icon: string, title: string, description: string];
  /** Actions on the rows ticked. Each gets the ids and a function that clears the selection. */
  bulk?: { label: string; icon: string; onRun: (ids: string[], done: () => void) => void }[];
  /** A line of totals for the rows that match the search and filters, shown under the table. */
  totals?: (rows: T[]) => ReactNode;
};

const SIZES = [10, 25, 50, 100];

export function Grid<T>({ name, rows, rowId, columns, placeholder = "Search", sort: initialSort, segments, filters = [], actions, onOpen, empty, bulk, totals }: Props<T>) {
  const [selected, setSelected] = useState<string[]>([]);
  const [query, setQuery] = useState("");
  const [segment, setSegment] = useState(segments?.[0]?.label ?? "");
  const [picked, setPicked] = useState<Record<string, string[]>>({});
  const [sort, setSort] = useState(initialSort ?? null);
  const [page, setPage] = useState(1);
  const [size, setSize] = useState(10);
  const [hiddenKeys, setHiddenKeys] = useState(() => columns.filter((column) => column.hidden).map((column) => column.key));
  const [pop, setPop] = useState<{ kind: string; anchor: HTMLElement; row?: T } | null>(null);

  const shown = columns.filter((column) => !hiddenKeys.includes(column.key));
  const byKey = (key: string) => columns.find((column) => column.key === key);

  const filtered = useMemo(() => {
    let list = rows;
    const test = segments?.find((s) => s.label === segment)?.test;
    if (test) list = list.filter(test);
    for (const filter of filters) {
      const values = picked[filter.key];
      const column = columns.find((c) => c.key === filter.key);
      if (values?.length && column) list = list.filter((row) => values.includes(String(column.value(row))));
    }
    const words = query.toLowerCase().split(/\s+/).filter(Boolean);
    if (words.length) {
      list = list.filter((row) => {
        const text = columns.map((column) => column.value(row)).join(" ").toLowerCase();
        return words.every((word) => text.includes(word));
      });
    }
    const column = sort ? columns.find((c) => c.key === sort[0]) : undefined;
    if (sort && column) {
      list = [...list].sort((a, b) => {
        const x = column.value(a);
        const y = column.value(b);
        if (x === "" || y === "") return x === y ? 0 : x === "" ? 1 : -1;
        const order = typeof x === "number" && typeof y === "number" ? x - y : String(x).localeCompare(String(y), "en", { numeric: true });
        return order * sort[1];
      });
    }
    return list;
  }, [rows, segments, segment, filters, picked, query, sort, columns]);

  const total = filtered.length;
  const pages = Math.max(1, Math.ceil(total / size));
  const current = Math.min(page, pages);
  const visible = filtered.slice((current - 1) * size, current * size);
  const isFiltered = Boolean(query) || Object.values(picked).some((values) => values.length);

  const rowActions = visible.map((row) => (actions?.(row) ?? []).filter((action): action is GridRowAction => Boolean(action)));
  const isEdit = (action: GridRowAction) => action.icon === "pencil";
  const isDelete = (action: GridRowAction) => action.icon === "trash-2";
  const has = {
    edit: rowActions.some((list) => list.some(isEdit)),
    delete: rowActions.some((list) => list.some(isDelete)),
    rest: rowActions.some((list) => list.some((action) => !isEdit(action) && !isDelete(action))),
  };
  const gap = <span className="ib sm gap" aria-hidden="true" />;

  function exportCsv() {
    const cell = (value: string | number) => `"${String(value).replace(/"/g, '""')}"`;
    const lines = [shown.map((column) => cell(column.label)), ...filtered.map((row) => shown.map((column) => cell(column.value(row))))];
    const url = URL.createObjectURL(new Blob([`\uFEFF${lines.map((line) => line.join(",")).join("\r\n")}`], { type: "text/csv" }));
    const link = document.createElement("a");
    link.href = url;
    link.download = `${name.toLowerCase().replace(/[^a-z0-9]+/g, "-")}.csv`;
    link.click();
    URL.revokeObjectURL(url);
  }

  // Rows that have since been filtered out or deleted do not stay selected.
  const selection = selected.filter((id) => filtered.some((row) => rowId(row) === id));
  const visibleIds = visible.map(rowId);
  const allVisible = visibleIds.length > 0 && visibleIds.every((id) => selection.includes(id));

  const firstPage = Math.max(1, Math.min(current - 2, pages - 4));
  const pageNumbers = Array.from({ length: Math.min(pages, firstPage + 4) - firstPage + 1 }, (_, i) => firstPage + i);
  const closePop = () => setPop(null);

  return (
    <section className="pn">
      {segments ? (
        <div className="tabs" role="tablist">
          {segments.map((s) => (
            <button
              key={s.label}
              type="button"
              role="tab"
              aria-selected={s.label === segment}
              onClick={() => {
                setSegment(s.label);
                setPage(1);
              }}
            >
              {s.label}
              <span className="cnt">{s.test ? rows.filter(s.test).length : rows.length}</span>
            </button>
          ))}
        </div>
      ) : null}

      <div className="gt">
        <div className="gs">
          <Icon name="search" />
          <input
            className="in"
            type="search"
            value={query}
            placeholder={placeholder}
            aria-label={placeholder}
            onChange={(event) => {
              setQuery(event.target.value);
              setPage(1);
            }}
          />
        </div>
        {filters.map((filter) => {
          const values = picked[filter.key] ?? [];
          return (
            <button
              key={filter.key}
              type="button"
              className={`fb ${values.length ? "on" : ""}`}
              aria-haspopup="listbox"
              onClick={(event) => setPop({ kind: `filter:${filter.key}`, anchor: event.currentTarget })}
            >
              <span className="trunc">
                {filter.label}
                {values.length ? `: ${values.length > 1 ? `${values.length} selected` : values[0]}` : ""}
              </span>
              <Icon name="chevron-down" />
            </button>
          );
        })}
        {isFiltered ? (
          <Button
            kind="g"
            onClick={() => {
              setPicked({});
              setQuery("");
            }}
          >
            Clear
          </Button>
        ) : null}
        <span className="sp" />
        <button type="button" className="ib" aria-label="Choose columns" title="Choose columns" onClick={(event) => setPop({ kind: "columns", anchor: event.currentTarget })}>
          <Icon name="columns-3" />
        </button>
        <button type="button" className="ib" aria-label="Export this list" title="Export this list" onClick={exportCsv}>
          <Icon name="download" />
        </button>
      </div>

      {bulk && selection.length ? (
        <div className="bulk">
          <b className="strong">{selection.length} selected</b>
          {bulk.map((action) => (
            <Button key={action.label} small icon={action.icon} onClick={() => action.onRun(selection, () => setSelected([]))}>
              {action.label}
            </Button>
          ))}
          <Button kind="g" small onClick={() => setSelected([])}>
            Clear selection
          </Button>
        </div>
      ) : null}

      {total === 0 ? (
        <div style={{ borderTop: "1px solid var(--line)" }}>
          {rows.length ? (
            <Empty icon="search-x" title="Nothing matches" description="Try a different search or clear the filters." />
          ) : (
            <Empty icon={empty?.[0] ?? "inbox"} title={empty?.[1] ?? "Nothing here yet"} description={empty?.[2] ?? "New records will appear in this list."} />
          )}
        </div>
      ) : (
        <>
          <div className="tw" tabIndex={-1}>
            <table className="g cards">
              <thead>
                <tr>
                  {bulk ? (
                    <th className="ck">
                      <input
                        type="checkbox"
                        aria-label="Select all on this page"
                        checked={allVisible}
                        onChange={() => setSelected(allVisible ? selection.filter((id) => !visibleIds.includes(id)) : [...new Set([...selection, ...visibleIds])])}
                      />
                    </th>
                  ) : null}
                  {shown.map((column) => {
                    const on = sort?.[0] === column.key;
                    return (
                      <th key={column.key} className={column.right ? "r" : ""} aria-sort={on ? (sort![1] > 0 ? "ascending" : "descending") : undefined}>
                        {column.noSort ? (
                          column.label
                        ) : (
                          <button type="button" onClick={() => setSort(on ? [column.key, sort![1] > 0 ? -1 : 1] : [column.key, 1])}>
                            {column.label}
                            <Icon name={on ? (sort![1] > 0 ? "arrow-up" : "arrow-down") : "arrow-up-down"} />
                          </button>
                        )}
                      </th>
                    );
                  })}
                  {actions ? (
                    <th className="ac">
                      <span className="sr">Actions</span>
                    </th>
                  ) : null}
                </tr>
              </thead>
              <tbody>
                {visible.map((row, rowIndex) => {
                  const list = rowActions[rowIndex];
                  const edit = list.find(isEdit);
                  const remove = list.find(isDelete);
                  const rest = list.filter((action) => action !== edit && action !== remove);
                  return (
                    <tr
                      key={rowId(row)}
                      className={`${onOpen ? "go" : ""} ${selection.includes(rowId(row)) ? "sel" : ""}`}
                      onClick={(event) => {
                        if (onOpen && !(event.target as HTMLElement).closest("button, a, input")) onOpen(row);
                      }}
                    >
                      {bulk ? (
                        <td className="ck">
                          <input
                            type="checkbox"
                            aria-label="Select row"
                            checked={selection.includes(rowId(row))}
                            onChange={() => {
                              const id = rowId(row);
                              setSelected(selection.includes(id) ? selection.filter((x) => x !== id) : [...selection, id]);
                            }}
                          />
                        </td>
                      ) : null}
                      {shown.map((column, index) => (
                        <td key={column.key} data-l={column.label} className={`${column.right ? "r num " : ""}${index === 0 ? "t1" : ""}`}>
                          {column.render ? column.render(row) : column.value(row)}
                        </td>
                      ))}
                      {actions ? (
                        <td className="ac">
                          {edit ? (
                            <button type="button" className="ib sm" aria-label={edit.label} title={edit.label} onClick={edit.onSelect}>
                              <Icon name="pencil" />
                            </button>
                          ) : has.edit ? (
                            gap
                          ) : null}
                          {remove ? (
                            <button type="button" className="ib sm del" aria-label={remove.label} title={remove.label} onClick={remove.onSelect}>
                              <Icon name="trash-2" />
                            </button>
                          ) : has.delete ? (
                            gap
                          ) : null}
                          {rest.length ? (
                            <button
                              type="button"
                              className="ib sm"
                              aria-label="More actions"
                              title="More actions"
                              aria-haspopup="menu"
                              onClick={(event) => setPop({ kind: "row", anchor: event.currentTarget, row })}
                            >
                              <Icon name="ellipsis" />
                            </button>
                          ) : has.rest ? (
                            gap
                          ) : null}
                        </td>
                      ) : null}
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          {totals ? (
            <div className="row" style={{ justifyContent: "flex-end", gap: 20, flexWrap: "wrap", padding: "10px 14px", borderTop: "1px solid var(--line)" }}>
              {totals(filtered)}
            </div>
          ) : null}
          <div className="gf">
            <span className="num">
              {(current - 1) * size + 1} to {Math.min(total, current * size)} of {total}
            </span>
            <button type="button" className="fb" style={{ height: 32 }} onClick={(event) => setPop({ kind: "size", anchor: event.currentTarget })}>
              {size} per page
              <Icon name="chevron-down" />
            </button>
            <div className="pg">
              <button type="button" aria-label="Previous page" disabled={current < 2} onClick={() => setPage(current - 1)}>
                <Icon name="chevron-left" />
              </button>
              {pageNumbers.map((number) => (
                <button key={number} type="button" aria-current={number === current ? "page" : undefined} onClick={() => setPage(number)}>
                  {number}
                </button>
              ))}
              <button type="button" aria-label="Next page" disabled={current >= pages} onClick={() => setPage(current + 1)}>
                <Icon name="chevron-right" />
              </button>
            </div>
          </div>
        </>
      )}

      {pop?.kind === "row" && pop.row ? (
        <Menu
          anchor={pop.anchor}
          onClose={closePop}
          items={(actions?.(pop.row) ?? []).filter((action): action is GridRowAction => Boolean(action) && !isEdit(action as GridRowAction) && !isDelete(action as GridRowAction))}
        />
      ) : null}
      {pop?.kind === "size" ? (
        <PickList
          anchor={pop.anchor}
          options={SIZES.map((n) => ({ value: n, label: `${n} per page` }))}
          value={[size]}
          onPick={([n]) => {
            setSize(n);
            setPage(1);
          }}
          onClose={closePop}
        />
      ) : null}
      {pop?.kind === "columns" ? (
        <PickList
          anchor={pop.anchor}
          right
          multi
          options={columns.slice(1).map((column) => ({ value: column.key, label: column.label }))}
          value={columns.slice(1).filter((column) => !hiddenKeys.includes(column.key)).map((column) => column.key)}
          onPick={(keys) => setHiddenKeys(columns.slice(1).filter((column) => !keys.includes(column.key)).map((column) => column.key))}
          onClose={closePop}
        />
      ) : null}
      {pop?.kind.startsWith("filter:") ? (
        <PickList
          anchor={pop.anchor}
          multi
          options={[...new Set(rows.map((row) => String(byKey(pop.kind.slice(7))?.value(row) ?? "")).filter(Boolean))].sort().map((value) => ({ value, label: value }))}
          value={picked[pop.kind.slice(7)] ?? []}
          onPick={(values) => {
            setPicked({ ...picked, [pop.kind.slice(7)]: values });
            setPage(1);
          }}
          onClose={closePop}
        />
      ) : null}
    </section>
  );
}
