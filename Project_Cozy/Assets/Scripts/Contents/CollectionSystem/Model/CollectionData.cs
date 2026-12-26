using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Assets.Scripts.Contents.CollectionSystem.Model
{
    /// <summary>
    /// 사진 데이터
    /// </summary>
    public class PhotoData
    {
        public Guid PhotoId { get; set; } = Guid.NewGuid();
        public string PhotoBase64 { get; set; } = string.Empty;
    }

    /// <summary>
    /// 도감 내의 회상 데이터
    /// </summary>
    public class MemoryData
    {
        //일단 사진 Base 64만 사용하자
        public PhotoData MemoryPhoto { get; set; } = null;
        public string Description = string.Empty;
    }

    /// <summary>
    /// 도감 내의 사진첩 데이터
    /// </summary>
    public class PhotoBookData
    {
        //사진 Base64
        public List<PhotoData> PhotoList { get; set; } = new List<PhotoData>();

        public void AddPhoto(PhotoData photo)
        {
            if (photo == null)
            {
                throw new ArgumentNullException(nameof(photo), "Photo cannot be null.");
            }
            if (photo.PhotoBase64 == null || photo.PhotoBase64.Length == 0)
            {
                throw new ArgumentException("PhotoBase64 cannot be null or empty.", nameof(photo));
            }
            if (photo.PhotoId == Guid.Empty)
            {
                throw new ArgumentException("PhotoId cannot be empty.", nameof(photo));
            }
            if (PhotoList.Any(p => p.PhotoId == photo.PhotoId))
            {
                throw new InvalidOperationException(
                    $"A photo with the same PhotoId already exists in the PhotoList. PhotoId: {photo.PhotoId}"
                );
            }
            if (PhotoList.Any(p => p.PhotoBase64 == photo.PhotoBase64))
            {
                throw new InvalidOperationException(
                    "A photo with the same PhotoBase64 already exists in the PhotoList."
                );
            }

            PhotoList.Add(photo);
        }

        public void RemovePhoto(Guid photoId)
        {
            var photoToRemove = PhotoList.FirstOrDefault(p => p.PhotoId == photoId);
            if (photoToRemove == null)
            {
                throw new KeyNotFoundException($"No photo found with the specified PhotoId: {photoId}");
            }
            PhotoList.Remove(photoToRemove);
        }
    }

    /// <summary>
    /// 도감 내의 Collection 데이터 구조
    /// 필드를 바꾸면 툴을 Publish 구성으로 다시 빌드해 Tool/Bin을 같은 커밋에 넣는다.
    /// 그러지 않으면 옛 툴로 내보낼 때 새 필드가 사라진다(옛 모델에 없는 속성은 읽을 때 버려진다).
    /// </summary>
    public class CollectionData
    {
        public Guid CollectionId { get; set; } = Guid.NewGuid();
        public bool IsCollected { get; set; } = false;

        // 게임의 캐릭터 대응표(CharacterOwnership) id와 같은 값. 이 값으로 해금 여부와 친밀도를 찾는다.
        public string CharacterId { get; set; } = string.Empty;

        // 해금에 필요한 누적 스폰 기운. 미해금 화면에 안내로 보여준다.
        public int RequiredSpawnEnergy { get; set; } = 0;
        public string Name { get; set; } = string.Empty;

        // 품종. 도감 프로필 첫 줄에 보인다.
        public string Breed { get; set; } = string.Empty;
        public int Age { get; set; } = 0;
        public int Height { get; set; } = 0;
        public DateTime Birthday { get; set; } = DateTime.MinValue;
        public string Hobby { get; set; } = string.Empty;

        // 게임에서 메인은 도감 가운데 큰 그림, 서브는 왼쪽 목록 썸네일(얼굴)이다. 서브가 없으면 썸네일도 메인을 쓴다.
        // 고양이는 오른쪽 아래의 동물 모습 그림이다.
        // 사진은 디코드하면 압축 없이 메모리에 올라가므로(가로×세로×4바이트) 긴 변 1024px 안쪽으로 넣는다.
        // (1024px는 기획 값이 아니라 상주 메모리를 아끼려고 개발 쪽에서 정한 기준이다.)

        // 모으기 전 보여줄 사진. 잠긴 화면은 그림 없이 안내 문구만 보여주므로 목록 썸네일(서브)만 넣으면 된다.
        // 메인은 서브가 없을 때 썸네일로 대신 쓰인다.
        public PhotoData ProfilePictureBase64_Main_Hidden { get; set; } = null;
        public PhotoData ProfilePictureBase64_Sub_Hidden { get; set; } = null;

        //모은 후 보여줄 사진
        public PhotoData ProfilePictureBase64_Main { get; set; } = null;
        public PhotoData ProfilePictureBase64_Sub { get; set; } = null;
        public PhotoData ProfilePictureBase64_Animal { get; set; } = null;
        public PhotoBookData PhotoBook { get; set; } = new PhotoBookData();
        public MemoryData Memory { get; set; } = new MemoryData();
    }

    /// <summary>
    /// Collection 데이터들을 묶은 데이터 - 최종 Json데이터
    /// </summary>
    public class CollectionBoolData
    {
        public List<CollectionData> collectionDataList { get; set; } = new List<CollectionData>();
    }
}
