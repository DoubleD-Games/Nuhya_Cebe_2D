namespace ModernWarfareRTS.Simulation.Projectiles
{
    /// <summary>
    /// Определяет обработку попадания боеприпаса.
    /// </summary>
    public enum ProjectileImpactBehavior
    {
        DirectDamage = 0,
        ExplodeOnImpact = 1,
        DelayedExplosion = 2
    }
}
