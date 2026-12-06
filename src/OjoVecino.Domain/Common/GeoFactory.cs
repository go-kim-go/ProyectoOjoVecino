using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace OjoVecino.Domain.Common;

public static class GeoFactory
{
    private static readonly GeometryFactory Factory =
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    public static Point CrearPunto(double latitud, double longitud)
    {
        return Factory.CreatePoint(new Coordinate(longitud, latitud));
    }
}
