using ActualLab.CommandR;
using Bit.Borm;
using BlazorInventory.Abstractions.Command;
using BlazorInventory.Abstractions.ViewModels;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace BlazorInventory.Client.Widgets;

public sealed partial class ImagesWidget
{
    /// <summary>
    /// Item to show images for
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Guid ItemId { get; set; }

    /// <inheritdoc />
    protected override Task<ICollection<ItemPhotoView>> ComputeState(CancellationToken cancellationToken) =>
        PhotoService.List(ItemId, cancellationToken);

    private bool _isLightboxOpen;
    private ItemPhotoView? _lightboxPhoto;
    private bool _isAddOpen;
    private bool _isEditOpen;

    private void OpenLightbox(ItemPhotoView photo)
    {
        _lightboxPhoto = photo;
        _isLightboxOpen = true;
    }

    private void OpenAdd()
    {
        Create = new();
        _isAddOpen = true;
    }

    private async Task SaveAdd()
    {
        await using var file = Create.File.OpenReadStream(10 * 1024 * 1024);
        using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream).ConfigureAwait(false);

        var command = new UpdateCommand<ItemPhotoView>
        {
            Obj = new ItemPhotoView
            {
                Title = Create.Title,
                Data = memoryStream.ToArray(),
                ContentType = Create.File.ContentType,
                FileName = Create.File.Name,
                ItemId = ItemId,
            },
        };
        await Commander.Call(command);
        _isAddOpen = false;
    }

    private void OpenEdit(ItemPhotoView photo)
    {
        _lightboxPhoto = photo;
        _isEditOpen = true;
    }

    private void SaveEdit()
    {
        var command = new UpdateCommand<ItemPhotoView>() { Obj = _lightboxPhoto };
        Commander.Call(command);
        _isEditOpen = false;
    }

    private void Delete(ItemPhotoView photo)
    {
        var command = new DeleteCommand<ItemPhotoView> { Obj = photo };
        Commander.Call(command);
    }

    private class CreateModel
    {
        public String? Title { get; set; }
        public IBrowserFile File { get; set; }
    }

    private CreateModel Create { get; set; }

    private readonly BormDefinition _addDefinition = BormBuilder.For<CreateModel>()
        .Title("Add Photo")
        .Field("Title", BormFieldType.Text, static f => f.Placeholder("Photo Title").MaxLength(128))
        .Field("File", BormFieldType.File, static f => f.Required().Accept("image/*").MaxFileSize(10 * 1024 * 1024))
        .Build();

    private readonly BormDefinition _editDefinition = BormBuilder.For<ItemPhotoView>()
        .Title("Edit Photo")
        .Field(static x => x.Title, static f => f.Placeholder("Photo Title").MaxLength(128))
        .Build();

    private static string ToBase64(byte[] image) => $"data:image/png;base64,{Convert.ToBase64String(image)}";
}