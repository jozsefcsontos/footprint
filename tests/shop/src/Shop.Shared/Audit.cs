namespace Shop.Shared;

// Dependency inversion: Shared declares IAuditTrail and uses it; Ordering implements it. In the source Shared does not
// depend on Ordering, so the module graph has no Shared -> Ordering arrow (the class graph still wires Auditor to
// OrderAuditTrail).
public interface IAuditTrail
{
    void Record(string entry);
}

public class Auditor(IAuditTrail trail)
{
    public void Audit(string entry) => trail.Record(entry);
}
