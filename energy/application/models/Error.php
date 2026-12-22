<?php
class Model_Error extends Zend_Db_Table
{
    protected $_name = 'errors';

    public function getErrorByDev($dts,$id)
    {
      $sql = $this->getAdapter()->select()
                   ->from($this->_name)
                   ->where("device_id=$id")
                   ->where("datetimestamp='$dts'");
         //echo $sql->__toString();
       $row = $this->getAdapter()->query($sql)->fetchObject();
        //var_dump(($row->error_message));
        if (isset($row->error_message)) {
         return true;
        }
	else {
           return false;
        }
    }

}