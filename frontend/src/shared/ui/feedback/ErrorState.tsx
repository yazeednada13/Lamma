import { Button } from "../Button";
import { Icon } from "../Icon";

/**
 * The one error screen (12.B4). <code>reference</code> is the server's trace id for an unexpected failure: shown so a
 * merchant can quote it, and it matches the server log line.
 */
export function ErrorState({ message, onRetry, reference }: { message: string; onRetry?: () => void; reference?: string | null }) {
  return (
    <div className="card empty" role="alert">
      <span className="chipi tone-brick" style={{ width: 56, height: 56, borderRadius: 18 }}>
        <Icon name="cloud-off" size={24} />
      </span>
      <div className="empty__title">ما قدرنا نحمّل الصفحة</div>
      <p className="muted">{message}</p>
      {onRetry && (
        <Button variant="outline" onClick={onRetry}>
          جرّب كمان مرة
        </Button>
      )}
      {reference && (
        <p className="caption">
          إذا تكرّر، ابعتلنا هالرقم: <bdi className="ltr" style={{ userSelect: "all" }}>{reference}</bdi>
        </p>
      )}
    </div>
  );
}
