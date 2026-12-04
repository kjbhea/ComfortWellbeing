-- 영양제 코드 (코드관리)
CREATE TABLE `wb_bherbcd` (
  `HerbCd`     varchar(10)   NOT NULL COMMENT '영양제 코드',
  `AplFrDate`  varchar(8)    NOT NULL COMMENT '적용시작일자',
  `AplToDate`  varchar(8)    DEFAULT NULL COMMENT '적용종료일자 (현재 적용분은 99991231)',
  `HerbNm`     varchar(100)  DEFAULT NULL COMMENT '한글명칭',
  `BasAmt`     int DEFAULT NULL       COMMENT '단가',
  `Company`    varchar(100)  DEFAULT NULL COMMENT '제조사',
  `Ingredient` varchar(1000) DEFAULT NULL COMMENT '성분',
  `TotalQty`   int DEFAULT NULL       COMMENT '총량',
  `Qty`        int DEFAULT NULL       COMMENT '1회섭취량',
  `Cnt`        int DEFAULT NULL       COMMENT '분량',
  `SortSeq`    int DEFAULT NULL       COMMENT '정렬순번 (코드 단위, 약속처방·수입집계표 정렬)',
  `BottleColor` varchar(10) DEFAULT NULL COMMENT '약병 색 RED/ORANGE/YELLOW/GREEN/BLUE/PURPLE, NULL=기본색(회색) (코드 단위)',
  `RegDate`    varchar(8)    DEFAULT NULL COMMENT '생성일자',
  `RegTime`    varchar(6)    DEFAULT NULL COMMENT '생성시간',
  `ModifyDate` varchar(8)    DEFAULT NULL COMMENT '수정일자',
  `ModifyTime` varchar(6)    DEFAULT NULL COMMENT '수정시간'
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci COMMENT='영양제 코드';
