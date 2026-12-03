-- 일일 재고관리
CREATE TABLE `wb_stockdaily` (
  `AplDate`    varchar(8)  NOT NULL COMMENT '재고일자',
  `HerbCd`     varchar(10) NOT NULL COMMENT '영양제 코드',
  `IWarhCnt`   int DEFAULT NULL     COMMENT '입고량',
  `UseCnt`     int DEFAULT NULL     COMMENT '사용량',
  `AdjsCnt`    int DEFAULT NULL     COMMENT '조정량',
  `StockCnt`   int DEFAULT NULL     COMMENT '재고량',
  `CarrfrCnt`  int DEFAULT NULL     COMMENT '전일재고량',
  `RegDate`    varchar(8)  DEFAULT NULL COMMENT '생성일자',
  `RegTime`    varchar(6)  DEFAULT NULL COMMENT '생성시간',
  `ModifyDate` varchar(8)  DEFAULT NULL COMMENT '수정일자',
  `ModifyTime` varchar(6)  DEFAULT NULL COMMENT '수정시간',
  PRIMARY KEY (`AplDate`, `HerbCd`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci COMMENT='일일 재고관리';
