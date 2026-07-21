using RideShare.Domain.Common;
using RideShare.Domain.Exceptions;

namespace RideShare.Domain.Entities;

public class City
{
    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public int GridX { get; private set; }
    public int GridY { get; private set; }

    private City()
    {
    }

    public static City Create(int id, string name, int gridX, int gridY)
    {
        if (!IslandGrid.IsValidCityId(id))
        {
            throw new ValidationException($"Invalid city id: {id}.");
        }

        if (IslandGrid.ToCityId(gridX, gridY) != id)
        {
            throw new ValidationException($"City coordinates do not match city id {id}.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ValidationException("City name is required.");
        }

        return new City
        {
            Id = id,
            Name = name.Trim(),
            GridX = gridX,
            GridY = gridY
        };
    }
}
